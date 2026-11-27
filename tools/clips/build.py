"""Turn a style's clip timelines into clip curves (all channels, every frame) and check them."""
import numpy as np

import choreo
import rigfk

FLAG_PATHS = {"cigarette": choreo.CIGARETTE, "lighter": choreo.LIGHTER, "flame": choreo.FLAME, "ember": choreo.EMBER}
RATE = 30.0


def base_row(rig, chans):
    """Every channel of this clip at the reference frame (body, weapon, pack, hand markers...)."""
    row = np.zeros(sum(len(ix) for _, _, ix in chans))
    ref = rig.ref
    for p, a, ix in chans:
        src = ref.idx.get((p, a))
        if src is not None:
            row[ix] = ref.values[rig.f0, src]
        elif a == 3:
            row[ix] = 1.0
    return row


def rotation_groups(chans):
    return [ix for p, a, ix in chans if a == 2]


def blend(a, b, w, groups):
    out = a + (b - a) * w
    for ix in groups:
        qa, qb = a[ix], b[ix]
        if np.dot(qa, qb) < 0:
            qb = -qb
        q = qa + (qb - qa) * w
        out[ix] = q / np.linalg.norm(q)
    return out


def build_clip(rig, style, chans, shipped, clip, ref=None):
    """clip = (length, frame_fn, events, blend_in (t0,t1) or None, blend_out (t0,t1) or None). ref: {path: quaternion},
    the sign each rotation curve's first key should agree with (see hemispheres)."""
    length, frame, events, blend_in, blend_out = clip
    idx = {(p, a): ix for p, a, ix in chans}
    groups = rotation_groups(chans)
    base = base_row(rig, chans)
    n = int(round(length * RATE)) + 1
    values = np.zeros((n, len(base)))
    reports = []
    cam = rig.find("Camera_animated")
    # SmokerLips 1/0 where the cigarette is left alone in the lips and where a hand takes it again: the client's true-length
    # correction (TrueLength.cs) keeps the lit tip where the clip put it meanwhile (at the flame, whatever the FOV squash)
    # SmokerHandoff (light-ups only): 0.1 s after the flame goes out, while the cigarette is still alone in the lips. The
    # client's experimental armed smoking (ArmedSmoke.cs) takes the cigarette over there and lets the weapon come back;
    # ordinary smokes ignore it.
    events, in_lips = list(events), False
    flame_seen, flame_off, handed = False, None, False
    for f in range(n):
        t = f / RATE
        hands, props, flags, dip = frame(t)
        lips = props.get("cigarette", ("",))[0] == "pose"
        if lips != in_lips:
            events.append((t, "SmokerLips", "", 1 if lips else 0))
            in_lips = lips
        flame = bool(flags.get("flame", False))
        if flame:
            flame_seen, flame_off = True, None
        elif flame_seen and flame_off is None:
            flame_off = t
        if not handed and flame_off is not None and lips and t >= flame_off + 0.1:
            events.append((t, "SmokerHandoff", "", 0))
            handed = True
        row = base.copy()
        rep = choreo.write_frame(rig, idx, row, hands, {}, {})
        poses = {}
        for name, spec in props.items():
            if spec[0] == "hand":
                _, side, grip = spec
                pp, pr = rep[side]["palm_root"]
                poses[name] = choreo.attach(rig, pp, pr, *grip)
            else:
                poses[name] = (spec[1], spec[2])
        choreo.write_frame(rig, idx, row, {}, poses, {FLAG_PATHS[k]: v for k, v in flags.items()})
        row[idx[(cam, 2)]] = style.cam_rotation(dip)
        values[f] = row
        reports.append((t, rep, poses))
    if blend_in is not None:
        t0, t1 = blend_in
        for f in range(n):
            t = f / RATE
            if t < t1:
                w = choreo_ease((t - t0) / (t1 - t0))
                shipped_row = shipped[min(f, len(shipped) - 1)]
                flags_ix = [ix[0] for (p, a), ix in idx.items() if a == "active"]
                keep = values[f, flags_ix].copy()
                values[f] = blend(shipped_row, values[f], w, groups)
                values[f, flags_ix] = keep
    if blend_out is not None:
        t0, t1 = blend_out
        last = shipped[-1]
        flags_ix = [ix[0] for (p, a), ix in idx.items() if a == "active"]
        for f in range(n):
            t = f / RATE
            if t > t0:
                w = choreo_ease((t - t0) / (t1 - t0))
                keep = values[f, flags_ix].copy()
                values[f] = blend(values[f], last, w, groups)
                values[f, flags_ix] = keep
    hemispheres(values, [(p, ix) for p, a, ix in chans if a == 2], ref)
    return values, reports, events


def hemispheres(values, groups, ref=None):
    """One sign per rotation curve: q and -q are the same rotation, but Unity evaluates a rotation curve one
    component at a time between keys, so a key pair of opposite signs passes through ~0 and the bone spins
    wildly for the frames in between (the right palm, its IK marker and the cigarette carrier flipped 24 times
    in the smoking clip: the right hand's snap toward the screen). Frame 0 takes the sign nearer `ref` (the
    smoking clip's first frame, the relaxed pose every clip passes through, so the game's crossfades between
    clips meet same-signed keys), or w >= 0; every later key takes the sign nearer the key before it."""
    for path, ix in groups:
        q = values[:, ix]
        r = ref.get(path) if ref else None
        if (np.dot(q[0], r) if r is not None else q[0, 3]) < 0:
            q[0] = -q[0]
        for f in range(1, len(q)):
            if np.dot(q[f], q[f - 1]) < 0:
                q[f] = -q[f]
        values[:, ix] = q


def between_keys(rig, chans, values, sub=6):
    """What the game shows between keys: every curve evaluated with the encoder's own cubic (cliplib.encode) at
    `sub` points per key, rotations normalized as Unity does. Returns the right/left palm's largest move and turn
    per sub-step (cm, deg), and the smallest |q| any rotation curve passes through (1.0 = no sign trouble)."""
    import cliplib
    h = 1.0 / RATE
    m = np.stack([cliplib._slopes(values[:, j], h) for j in range(values.shape[1])], axis=1)
    n = len(values)
    us = np.arange(sub) / sub
    rows = []
    for k in range(n - 1):
        v0, v1, m0, m1 = values[k], values[k + 1], m[k], m[k + 1]
        dv = (v1 - v0) / h
        b = (3 * dv - 2 * m0 - m1) / h
        a = (m0 + m1 - 2 * dv) / (h * h)
        for u in us:
            dt = u * h
            rows.append(((a * dt + b) * dt + m0) * dt + v0)
    rows.append(values[-1])
    dense = np.array(rows)
    groups = rotation_groups(chans)
    min_norm = min(float(np.linalg.norm(dense[:, ix], axis=1).min()) for ix in groups) if groups else 1.0
    pose = rigfk.Pose(rig.rest, rig.parent, chans, dense)
    out = {"min |q|": round(min_norm, 3)}
    for side in "LR":
        marker = rig.find(f"weapon_{side}_IK_marker")
        pts, rots = [], []
        for f in range(len(dense)):
            T, R, _ = pose.world(f, marker)
            pts.append(rig.to_cam(T))
            rots.append(R)
        pts = np.array(pts)
        step = np.linalg.norm(np.diff(pts, axis=0), axis=1) * 100
        turn = [np.degrees(2 * np.arccos(min(1.0, abs(float(np.dot(rots[i], rots[i + 1])))))) for i in range(len(rots) - 1)]
        i = int(np.argmax(turn))
        out[side] = {"max cm/step": round(float(step.max()), 2), "max deg/step": round(float(turn[i]), 1),
                     "at": round(i / (RATE * sub), 2)}
    return out


def choreo_ease(u):
    u = min(max(u, 0.0), 1.0)
    return u * u * (3 - 2 * u)


def check(rig, chans, values, scene=None, every=3, props_shown=None):
    """Per-clip numbers: fastest palm move per frame (camera space), wrist ranges, prop penetration."""
    pose = rigfk.Pose(rig.rest, rig.parent, chans, values)
    out = {}
    for side in "LR":
        palm = rig.find(f"Base Human{side}Palm")
        pts = np.array([rig.to_cam(pose.world(f, palm)[0]) for f in range(len(values))])
        step = np.linalg.norm(np.diff(pts, axis=0), axis=1) * 100
        acc = np.abs(np.diff(step)) if len(step) > 1 else np.zeros(1)
        out[side] = {"max cm/frame": round(float(step.max()), 2), "at": round(float(np.argmax(step) / RATE), 2),
                     "max jerk cm/frame^2": round(float(acc.max()), 2), "jerk at": round(float((np.argmax(acc) + 1) / RATE), 2)}
    return out
