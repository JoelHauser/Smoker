"""The cigarettes' Zibbo and SurvL light-ups with the lighter held as beside a cigar (cigar_tools.HOLDS): run on the AUTHORED bundle, before flow.py.

    python -I tools/clips/cigarette_holds.py --spt H:/SPT4.1.X --bundle AUTHORED.bundle --out OUT.bundle [--only text]

style_tools' fits hold both lighters on a clenched fist (Joel, round 12: "really unnatural"); the cigars' holds were set by hand from photos of
real ones, and Joel wants the cigarettes' light-ups to have them too. Nothing is authored again (hours of fits): in the built clips the lighter, the
cigarette, the flame and every event stay as they are, and the left hand is put round the lighter anew in every frame that shows it. The thumb's
moves are timed by the clip's own timeline (the lid, the wheel, the cap, the lever). The hand comes from the clip's own pose while the pack is
away and the lighter not yet out, and goes back to it once the lighter is put away, both out of the view. A clip already held so is refused.
"""
import argparse
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build  # noqa: E402
import choreo  # noqa: E402
import cliplib  # noqa: E402
import cigar_tools  # noqa: E402
import rigfk  # noqa: E402
import timeline  # noqa: E402

FRAME = 1.0 / build.RATE
AFTER = 0.40                    # s after the lighter is away: back in the clip's own pose
# the hand cupped round the flame stands this much further off (camera frame, m): the fingers wrapped round the SurvL reach where its palm was
# (16.8 mm into it on the thickest glove). With it every glove is 9 mm clear or more and the flame as open to the eye as before.
CUP_OFF = {"surv": np.array([0.020, 0.020, 0.0])}
CUP_NEAR = 0.11                 # ... all of it at the cup, easing to none this far from there on its way in and out


def tool_of(name):
    return next((t for t in cigar_tools.TOOLS if name.startswith(f"smoker_start_{t}")), None)


def grip_of(tool):
    x, y, z, turn, slant = cigar_tools.HOLDS[tool]["seat"]
    m = cigar_tools.about("z", turn) @ cigar_tools.about("y", slant) @ np.diag([-1.0, 1.0, -1.0])
    return np.array([x, y, z]) / 1000.0, choreo.frame_from(m[:, 0], m[:, 1])


def moves(ks):
    """[(from, to, up?)]: the spans over which a channel's value changes for good."""
    out, ks = [], sorted(ks)
    for (t0, a), (t1, b) in zip(ks, ks[1:]):
        if abs(b - a) < 1e-6:
            continue
        if out and t0 - out[-1][1] < 1e-6 and out[-1][2] == (b > a):
            out[-1][1] = t1
        else:
            out.append([t0, t1, b > a])
    return out


def thumb_keys(tool, tl):
    """[(t, thumb)]: the hold's thumb at the clip's own moments (cigar_tools.HOLDS' strike, let and close, whose times are these)."""
    pose = {k: np.asarray(v, float) for k, v in cigar_tools.HOLDS[tool]["thumbs"].items()}
    mix = lambda a, b, u: pose[a] * (1.0 - u) + pose[b] * u
    if tool == "zibbo":
        lid = sorted(tl.channels[("Lid", "ry")])
        opens = lid[1][0]                                                   # (the first key is the frame before it moves)
        far = [t for t, v in lid if v < -120.0 and t > opens + 0.5]
        shuts = min(far)
        keys = [(opens - 0.04, pose["lid"])] + [(opens + FRAME * k, mix("lid", "flung", u)) for k, u in enumerate((0.0, 0.05, 0.4, 1.0))]
        keys.append((opens + 4 * FRAME, mix("flung", "lit", 0.35)))
        wheel = moves(tl.channels[("Wheel", "ry")])
        for k, (t0, _, _) in enumerate(wheel):
            if k:                                                           # (a dud: the thumb off the wheel, then back on it)
                keys.append((t0 - 0.30, pose["lit"]))
            keys.append((t0 - 0.066, pose["wheel"]))
            keys += [(t0 + d, mix("wheel", "lit", u)) for d, u in ((0.0, 0.0), (0.033, 0.12), (0.067, 0.24), (0.100, 0.36), (0.133, 0.48), (0.213, 0.85), (0.353, 1.0))]
        keys += [(shuts - 0.20, pose["lit"]), (shuts, mix("wheel", "lit", 1.06))]
    else:
        opens = sorted(tl.channels[("Cap", "ry")])[1][0]
        keys = [(opens - 0.04, pose["cap"])] + [(opens + FRAME * k, mix("cap", "flung", u)) for k, u in enumerate((0.0, 0.0, 0.2, 1.0, 1.0))]
        keys.append((opens + 0.24, pose["rest"]))
        for t0, t1, down in moves(tl.channels[("Lever", "tx")]):
            keys += [(t0, pose["rest" if down else "lit"]), (t1, pose["lit" if down else "rest"])]
    keys.sort(key=lambda k: k[0])
    assert all(b[0] - a[0] > 1e-3 for a, b in zip(keys, keys[1:])), [round(k[0], 3) for k in keys]
    return keys


def part_way(spec_tl):
    """The SurvL's cap stops short of all the way over (cigar_tools.CAP_OPEN): it would lie in the forefinger's knuckle."""
    ks = spec_tl.channels[("Cap", "ry")]
    full = min(v for _, v in ks)
    spec_tl.channels[("Cap", "ry")] = [(t, v if v > -45.0 else -45.0 + (v + 45.0) * (cigar_tools.CAP_OPEN + 45.0) / (full + 45.0)) for t, v in ks]


def slerped(a, b, w):
    return choreo.slerp(np.asarray(a, float), np.asarray(b, float), w)


def cup_off(rig, old, out, idx, by, lips):
    """The right hand's cup moved off by `by`, the way there and back with it; nothing outside the time the cigarette is left in the lips."""
    find = rig.find
    marker, goal = find("weapon_R_IK_marker"), find("Bend_Goal_Right")
    f1, palm = find("Base HumanRForearm1"), find("Base HumanRPalm")
    wT, wR, _ = rig.fixed_world(find("weapon"))
    lit = np.nonzero(out[:, idx[(choreo.FLAME, "active")][0]] > 0.5)[0]
    cup = old.world(int(lit[len(lit) // 2]), palm)[0]
    let = max(t for t, on in lips if on and t < lit[0] * FRAME)              # the hand lets go of it for the light, and takes it again
    take = min(t for t, on in lips if not on and t > lit[-1] * FRAME)
    out_at = (lit[-1] + 1) * FRAME
    span, most = [], 0.0
    for f in range(len(out)):
        cache = {}
        T, R, _ = old.world(f, palm, cache)
        w = 1.0 - build.choreo_ease(np.linalg.norm(rig.to_cam(T) - rig.to_cam(cup)) / CUP_NEAR)
        t = f * FRAME
        w *= build.choreo_ease((t - let) / 0.6) * build.choreo_ease((take - FRAME - t) / (take - FRAME - out_at))
        if w <= 0.0:
            continue
        hint = rig.dir_to_cam(old.world(f, goal, cache)[0] - old.world(f, f1, cache)[0])
        PT = rig.to_root(rig.to_cam(T) + by * w)
        locs, elbow, wrist, _ = choreo.solve_arm(rig, "R", PT, R, hint)
        for p, q in locs.items():
            out[f, idx[(p, 2)]] = q
        out[f, idx[(marker, 1)]] = rigfk.qrot(choreo.qinv(wR), PT - wT)
        out[f, idx[(goal, 1)]] = rigfk.qrot(choreo.qinv(wR), elbow + rig.dir_to_root(hint) * 0.25 - wT)
        span.append(f * FRAME)
        most = max(most, abs(wrist[0]), abs(wrist[1]))
    return f"{span[0]:.2f}..{span[-1]:.2f} s, wrist {most:.0f}"


def rehold(rig, name, values, chans, events):
    """The clip's values and events with its lighter in the new hold, and a report."""
    from scipy.interpolate import PchipInterpolator
    tool = tool_of(name)
    idx = {(p, a): ix for p, a, ix in chans}
    tl_event = next(e for e in events if e["functionName"] == "SmokerTimeline")
    tl = timeline.parse(tl_event["data"])
    grip = grip_of(tool)
    keys = thumb_keys(tool, tl)
    thumb = PchipInterpolator([k[0] for k in keys], np.array([k[1] for k in keys]), axis=0)
    shown = np.nonzero(values[:, idx[(choreo.LIGHTER, "active")][0]] > 0.5)[0]
    a, b = shown[0], shown[-1]
    empty = max((t for t, v in tl.channels.get(("Pack", "vis"), []) if v == 0.0), default=a * FRAME - 0.3)
    find = rig.find
    marker, goal = find("weapon_L_IK_marker"), find("Bend_Goal_Left")
    up, f1, palm = (find("Base HumanL" + n) for n in ("Upperarm", "Forearm1", "Palm"))
    old, out = rigfk.Pose(rig.rest, rig.parent, chans, values), values.copy()
    wT, wR, _ = rig.fixed_world(find("weapon"))
    curls = cigar_tools.HOLDS[tool]["curls"]
    report = {"moved": 0.0, "wrist": [], "late": 0.0}
    n = len(values)
    for f in range(n):
        t = f * FRAME
        w = 1.0 if a <= f <= b else build.choreo_ease((t - empty) / max(a * FRAME - empty, 1e-6)) if f < a else 1.0 - build.choreo_ease((t - b * FRAME) / AFTER)
        if w <= 0.0:
            continue
        cache = {}
        T, R, _ = old.world(f, palm, cache)
        E = old.world(f, f1, cache)[0]
        G = old.world(f, goal, cache)[0]
        if f <= a:                      # (before it is out: where it will be in the hand; after: where it was)
            LT, LR = choreo.attach(rig, T, R, *choreo.relative(*old.world(a, palm)[:2], *old.world(a, choreo.LIGHTER_CARRIER)[:2]))
        elif f > b:
            LT, LR = choreo.attach(rig, T, R, *choreo.relative(*old.world(b, palm)[:2], *old.world(b, choreo.LIGHTER_CARRIER)[:2]))
        else:
            LT, LR = old.world(f, choreo.LIGHTER_CARRIER, cache)[:2]
        # the palm that holds it: its place in the hand taken off
        PR = rigfk.qmul(LR, choreo.qinv(grip[1]))
        PT = LT - rigfk.qrot(PR, grip[0])
        if f == a and np.linalg.norm(PT - T) < 0.004:
            sys.exit(f"{name}: already held so")
        PT, PR = T + (PT - T) * w, slerped(R, PR, w)
        hint = rig.dir_to_cam(G - E)
        locs, elbow, wrist, far = choreo.solve_arm(rig, "L", PT, PR, hint)
        for p, q in locs.items():
            out[f, idx[(p, 2)]] = q
        th = thumb(min(max(t, keys[0][0]), keys[-1][0]))
        for p, q in choreo.finger_rotations(rig, "L", {1: tuple(th[:3]), **curls}, {}, float(th[3])).items():
            out[f, idx[(p, 2)]] = slerped(rigfk.qnorm(values[f, idx[(p, 2)]]), q, w)
        out[f, idx[(marker, 1)]] = rigfk.qrot(choreo.qinv(wR), PT - wT)
        out[f, idx[(marker, 2)]] = rigfk.qmul(choreo.qinv(wR), PR)
        out[f, idx[(goal, 1)]] = rigfk.qrot(choreo.qinv(wR), elbow + rig.dir_to_root(hint) * 0.25 - wT)
        report["wrist"].append(wrist)
        report["moved"] = max(report["moved"], float(np.linalg.norm(PT - T)))
        report["late"] += far
    if tool in CUP_OFF and not name.startswith(f"smoker_start_{tool}_o"):
        report["cup"] = cup_off(rig, old, out, idx, CUP_OFF[tool], [(e["time"], e["intParameter"]) for e in events if e["functionName"] == "SmokerLips"])
    # each rotation curve keeps the sign it had where nothing changed (cliplib writes it component by component)
    for (p, at), ix in idx.items():
        if at == 2:
            q = out[:, ix]
            for f in range(1, n):
                if np.dot(q[f], q[f - 1]) < 0:
                    q[f] = -q[f]
            out[:, ix] = q
    if tool == "surv":
        part_way(tl)
        tl_event["data"] = tl.spec()
    wr = np.array(report.pop("wrist"))
    return out, events, f"moved {report['moved'] * 100:.1f} cm; wrist {np.round(wr.min(0))} .. {np.round(wr.max(0))}; out of reach {report['late']:.0f}; cup off {report.get('cup')}; end {np.abs(out[-1] - values[-1]).max():.1e}"


def main():
    import UnityPy
    ap = argparse.ArgumentParser()
    for x in ("--spt", "--bundle", "--out"):
        ap.add_argument(x, required=True)
    ap.add_argument("--only", default="")
    args = ap.parse_args()
    rest, parent = rigfk.load_rig(args.spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    env = UnityPy.load(args.bundle)
    clips = {o.read_typetree()["m_Name"]: o for o in env.objects if o.type.name == "AnimationClip"}
    ref = clips["smoker_smoke_1"].read_typetree()
    rig = choreo.Rig(rest, parent, rigfk.Pose(rest, parent, cliplib.channels(ref, paths), cliplib.decode(ref)[1].copy()), 0)
    done = 0
    for name, obj in sorted(clips.items()):
        if tool_of(name) is None or args.only not in name:
            continue
        tree = obj.read_typetree()
        chans = cliplib.channels(tree, paths)
        values, events, said = rehold(rig, name, cliplib.decode(tree)[1], chans, tree["m_Events"])
        cliplib.encode(tree, values, events=events, stepped=[ix[0] for p, a, ix in chans if a == "active"])
        obj.save_typetree(tree)
        done += 1
        print(f"{name}: {said}", flush=True)
    data = env.file.save(packer="original")
    with open(args.out, "wb") as fh:
        fh.write(data)
    print(f"{done} clips; wrote {args.out} ({len(data)} bytes)")


if __name__ == "__main__":
    main()
