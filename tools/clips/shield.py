"""The shield: the right hand cupped round the Crickent's flame, fitted on the glove skin against the left hand as it
finally holds the lighter.

2026-11-29 (Joel: "the hand sits in front of the cigarette without actually shielding the ignition area"): the fit before
scored blocked directions round the flame, and a closed fist 1 cm past the tip, the back of its thumb to the flame and 0 mm
from the cigarette, blocked the most (cover 62-66%, the same pose in every grip). Cover alone says nothing about a cup. Now
the hand is BUILT round the flame: its palm faces it, the flame lies over the palm in the hollow of the fingers, the fingers
curl past it, and the thumb stays up alongside the index, off the cigarette and off the eye's line. Beside it, not behind it (Joel, same
day, on the first fit: "still in front of the cig": a palm square on to the flame 3 cm past the tip also "faces" it): the palm
is on the right, the tip and the flame lie INSIDE the hollow, skin to the right of them and past them on the far side. Every candidate is one
skinned hand moved rigidly, judged on the skin.
"""
import itertools
import math

import numpy as np
from scipy.spatial import cKDTree

import choreo
import contact
import grasp
import preview
import rigfk
import style_classic as sc

CROSS_OK = 0.0005
PALM_MID = 0.075                 # the palm's middle from its bone along the fingers (m)
# fingers together, gently curled; the thumb alongside the index
CUPS = {
    "cup": ({1: (24, 26, 16), 2: (32, 42, 24), 3: (34, 44, 26), 4: (36, 46, 26), 5: (38, 46, 28)}, {1: -10, 2: 5, 3: 1, 4: -4, 5: -9}),
}
CLEAR_FLAME, CLEAR_CIG, CLEAR_LEFT = 0.018, 0.009, 0.008


def cup(h, at):
    """How `at` (camera frame) lies in hand h: off = deg between the palm's normal and the way from the palm's middle to it;
    out = m out from the palm bone; along = m along the fingers from it; side = m across."""
    f, p = sc.nrm(h.fingers), sc.nrm(h.palmar)
    d = np.asarray(at) - np.asarray(h.pos)
    to = d - f * PALM_MID
    off = math.degrees(math.acos(max(-1.0, min(1.0, float(np.dot(sc.nrm(to), p))))))
    return dict(off=off, out=float(d @ p), along=float(d @ f), side=float(d @ np.cross(f, p)))


def fit(style, left):
    """(hand, report): cached by the left hand, the lighter's grip and this file's version."""
    return grasp._cached(grasp._key("shield v3b", left, np.asarray(style.light_grip[0]), np.asarray(style.light_grip[1])),
                         lambda: _fit(style, left))


def _fit(style, left):
    import frame_check as fc
    finals, n = fit_shield_skin(style, left)
    probe = style.probe
    first = None                     # (none clear of it: the one least in it)
    for cost, h, t, _, wrist in finals:
        cross = []
        for k, hm in enumerate(probe.hands):
            V = probe.verts({"L": left, "R": h})[k]
            cross.append(fc.hands_crossing(V, hm, fc.arm_sides(hm), np.asarray(hm.labels))[0])
        rep = dict(t, cost=round(float(cost), 1), wrist=[float(w) for w in wrist], candidates=n, cross_mm=round(max(cross) * 1000, 1))
        grasp.say(f"    shield candidate {rep}")
        if first is None or rep["cross_mm"] < first[1]["cross_mm"]:
            first = (h, rep)
        if max(cross) <= CROSS_OK:
            return h, rep
    return first


def fit_shield_skin(self, left):
    """self: Tools. left: the final lit left hand."""
    import frame_check
    rig, probe = self.rig, self.probe
    SQ, cp, ax = choreo.SQ, rig.cam_pos, rig.cam_axes
    cam = lambda P: (P * SQ - cp) @ ax
    pose = self.tool_pose(left, self.light_grip)
    M = preview.q2m(pose[1])
    k = probe.ref
    Vl = probe.verts({"L": left})[k]
    hm = probe.hands[k]
    labels = np.asarray(hm.labels)
    nl = contact.vertex_normals(Vl, hm.tris)
    Ls = np.nonzero(frame_check.arm_sides(hm) == "L")[0]
    flame = pose[0] + M @ sc.NOZZLE + self.up * 0.010
    tip = np.asarray(self.tip_light)
    lips = np.asarray(self.lip_light[0])
    Ls = Ls[np.linalg.norm(Vl[Ls] - flame, axis=1) < 0.18]
    Pl, Nl = Vl[Ls], nl[Ls]
    tree = cKDTree(Pl)
    flame_c, tip_c, lips_c = rig.to_cam(flame), rig.to_cam(tip), rig.to_cam(lips)
    mid_c = 0.5 * (flame_c + tip_c)                              # what the hand goes round: the flame at the tip
    dirs = np.array([(math.cos(math.radians(e)) * math.cos(math.radians(a)), math.sin(math.radians(e)),
                      math.cos(math.radians(e)) * math.sin(math.radians(a))) for a in range(0, 360, 20) for e in (-15, 0, 15, 30)])
    exposed = dirs[dirs @ (-flame_c / np.linalg.norm(flame_c)) < 0.3]

    def blocked(Pc, reach):
        q = Pc - flame_c
        d = np.linalg.norm(q, axis=1)
        m = (d > 0.008) & (d < reach)
        if not m.any():
            return np.zeros(len(exposed), bool)
        return (exposed @ (q[m] / d[m, None]).T).max(1) > math.cos(math.radians(9))

    left_block = blocked(cam(Pl), 0.09)
    # the directions a shield has to close: to the right, round to straight ahead, and just left of ahead
    sector = {n: np.array([dirs_ for a in az for e in (-25, -10, 5, 20)
                           for dirs_ in [(math.cos(math.radians(e)) * math.sin(math.radians(a)), math.sin(math.radians(e)),
                                          math.cos(math.radians(e)) * math.cos(math.radians(a)))]])
              for n, az in {"right": (50, 70, 90, 105), "ahead": (-10, 5, 20, 35), "left": (-40, -25)}.items()}

    def closed(Pc, at, n, reach):
        q = Pc - at
        d = np.linalg.norm(q, axis=1)
        m = d < reach
        return float(((sector[n] @ (q[m] / d[m, None]).T).max(1) > math.cos(math.radians(10))).mean()) if m.any() else 0.0

    ts = np.array([flame_c, tip_c])
    tn = np.linalg.norm(ts, axis=1)
    lo, hi = np.array([-14.3, -7.35, -56.4]) * self.CK, np.array([14.3, 7.35, 56.4]) * self.CK
    base = self.shield
    clouds = {}
    for name, (curls, spreads) in CUPS.items():
        h = sc.Hand(base.pos, base.fingers, base.palmar, base.hint, curls, spreads)
        V = probe.verts({"R": h})[k]
        Rs = np.nonzero((frame_check.arm_sides(hm) == "R") & (np.linalg.norm(V - rig.to_root(h.pos), axis=1) < 0.21))[0]
        T, R = rig.to_root(h.pos), preview.q2m(choreo.palm_rotation(rig, h.fingers, h.palmar))
        lab = labels[Rs]
        clouds[name] = ((V[Rs] - T) @ R, curls, spreads, np.array([x.endswith("3") and "thumb" not in x for x in lab]))
    best = [1e9]
    pool = []

    def evaluate(h, cloud, tips):
        g = cup(h, mid_c)
        c = (2.0 * max(0.0, g["off"] - 30.0) + 4e3 * max(0.0, 0.036 - g["out"]) + 4e3 * max(0.0, g["out"] - 0.056)
             + 2e3 * max(0.0, 0.060 - g["along"]) + 2e3 * max(0.0, g["along"] - 0.105))
        p0 = sc.nrm(h.palmar)
        c += 150 * max(0.0, float(p0[0]) + 0.60)                                   # the palm faces left: the hand is beside it
        c += 1500 * max(0.0, float((h.pos + sc.nrm(h.fingers) * 0.05)[2]) - mid_c[2] - 0.015)      # its heel no further than the tip
        T, R = rig.to_root(h.pos), preview.q2m(choreo.palm_rotation(rig, h.fingers, h.palmar))
        P = cloud @ R.T + T
        Pc = cam(P)
        # the fingertips come out past the flame, seen from the palm: that is the cup
        past = float(np.median((Pc[tips] - mid_c) @ sc.nrm(h.palmar))) if tips.any() else -0.05
        c += 2e3 * max(0.0, 0.004 - past)
        shut = {n_: max(closed(Pc, flame_c, n_, 0.075), 0.0) for n_ in sector}
        c += 90 * max(0.0, 0.95 - shut["right"]) + 110 * max(0.0, 0.95 - shut["ahead"]) + 40 * max(0.0, 0.5 - shut["left"])
        # the tip is in the hollow: hand nearer the eye than it on the right, not only past it
        near_ = Pc[(Pc[:, 2] < tip_c[2] - 0.012) & (Pc[:, 0] > tip_c[0]) & (np.abs(Pc[:, 1] - tip_c[1]) < 0.035)]
        c += 60 * (len(near_) == 0)
        q = np.abs((P - pose[0]) @ M - (lo + hi) / 2) - (hi - lo) / 2
        d_light = float((np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(1), 0)).min())
        d_flame = float(np.linalg.norm(Pc - flame_c, axis=1).min())
        ab = tip_c - lips_c
        u = np.clip((Pc - lips_c) @ ab / (ab @ ab), 0, 1)
        d_cig = float(np.linalg.norm(Pc - (lips_c + u[:, None] * ab), axis=1).min()) - 0.0039
        c += (90e2 * max(0, 0.004 - d_light) + 60e2 * max(0, CLEAR_FLAME - d_flame) + 6e2 * max(0, d_flame - 0.030)
              + 60e2 * max(0, CLEAR_CIG - d_cig))
        n = np.linalg.norm(Pc, axis=1)
        for t_, tn_ in zip(ts, tn):
            m = (Pc[:, 2] > 0.02) & (n < tn_ + 0.004)             # nothing of it between the eye and the flame or the tip
            if m.any():
                ang = np.degrees(np.arccos(np.clip((Pc[m] / n[m, None]) @ (t_ / tn_), -1, 1))).min()
                c += 25 * max(0.0, 6.0 - ang)
        cov = blocked(Pc, 0.07)
        both = float((cov | left_block).mean())
        # a wall round the flame, never a roof over it (its heat): the palm stays near upright and nothing is above the flame
        c += 160 * max(0.0, -0.50 - float(sc.nrm(h.palmar)[1]))
        v = Pc - flame_c
        over = v[(v[:, 1] > 0.005) & (v[:, 1] < 0.07)]
        if len(over):
            lean = np.degrees(np.arctan2(np.hypot(over[:, 0], over[:, 2]), over[:, 1])).min()
            c += 4 * max(0.0, 16.0 - lean)
        # out beyond the flame, where the inside of the cup shows: beside the face the back of the thumb fills the view
        c += 900 * max(0.0, 0.10 - float(h.pos[2])) + 1200 * max(0.0, 0.095 - float(np.percentile(n, 1)))
        # round the flame, not standing over it and filling the view above it
        c += 18 * max(0.0, (Pc[:, 1].max() - tip_c[1]) * 100 - 5.0)
        if c > best[0] + 80:
            return c, None
        d, j = tree.query(P, distance_upper_bound=0.05)
        ok = np.isfinite(d)
        gap = 0.05
        if ok.any():
            s = np.einsum("ij,ij->i", P[ok] - Pl[j[ok]], Nl[j[ok]])
            gap = float(np.where((s < 0) & (d[ok] < 0.035), -d[ok], d[ok]).min())
        c += 120e2 * max(0, CLEAR_LEFT - gap) if gap >= 0 else 30 + 120e2 * (CLEAR_LEFT - gap)
        return c, dict(palm_off_deg=round(g["off"]), out_cm=round(g["out"] * 100, 1), along_cm=round(g["along"] * 100, 1),
                       tips_past_cm=round(past * 100, 1), right=round(shut["right"], 2), ahead=round(shut["ahead"], 2), left=round(shut["left"], 2), cover_right=round(float(cov.mean()), 2), cover_both=round(both, 2),
                       left_gap_mm=round(gap * 1000, 1), lighter_mm=round(d_light * 1000, 1), flame_cm=round(d_flame * 100, 1),
                       cig_mm=round(d_cig * 1000, 1))

    def wrist_cost(h):
        fl, dv, tw = (abs(float(x)) for x in self.wrist("R", h))
        return (self.cost("R", h) + 2 * max(0.0, fl - 50) + 3 * max(0.0, dv - 22) + max(0.0, tw - 75)
                + 2.0 * max(0.0, self.elbow_out(h) - 45.0))

    def consider(h, name, step, keep):
        cloud, _, _, tips = clouds[name]
        c0 = wrist_cost(h)
        if c0 >= best[0] + 80:
            return
        c, t = evaluate(h, cloud[::step], tips[::step])
        if t is None:
            return
        if keep:
            pool.append((c + c0, h, name))
        if c + c0 < best[0]:
            best[:] = [c + c0, h, t, name, tuple(float(x) for x in self.wrist("R", h))]

    # the palm from "facing left" round to "facing the face", tipped up or down; the fingers from up to level across
    for name, (_, curls, spreads, _) in clouds.items():
        for az, el in itertools.product(range(-15, 61, 15), (-30, -10, 10)):
            a_, e_ = math.radians(az), math.radians(el)
            palmar = np.array([-math.cos(e_) * math.cos(a_), math.sin(e_), -math.cos(e_) * math.sin(a_)])
            ref = sc.nrm(np.array([0.0, 1.0, 0.0]) - palmar * palmar[1])
            for ang in range(-120, 121, 15):
                f = sc.nrm(sc.rodrigues(ref, palmar, ang))
                side = np.cross(f, palmar)
                for al, ou, sd in itertools.product((0.07, 0.085, 0.10), (0.040, 0.050), (-0.015, 0.0, 0.015)):
                    consider(sc.Hand(mid_c - f * al - palmar * ou - side * sd, f, palmar, (0.75, -0.65, 0.05), curls, spreads), name, 4, True)
    pool.sort(key=lambda r: r[0])
    starts, n = [], len(pool)
    for c, h, nm in pool:
        if all(np.linalg.norm(h.pos - o.pos) > 0.012 or float(h.palmar @ o.palmar) < 0.9 or float(h.fingers @ o.fingers) < 0.9
               for _, o, _ in starts):
            starts.append((c, h, nm))
        if len(starts) >= 14:
            break
    finals = []
    for c, h, nm in starts:
        best[:] = [1e9, h]
        for step in (0.010, 0.006, 0.003):
            h0 = best[1]
            for d in itertools.product((-step, 0, step), repeat=3):
                for fl, dv, tw in itertools.product((-10, 0, 10) if step > 0.004 else (-4, 0, 4), repeat=3):
                    consider(sc.turned(h0, flex=fl, dev=dv, twist=tw, move=d), nm, 2, False)
        if len(best) > 2:
            finals.append(list(best))
    finals.sort(key=lambda r: r[0])
    return finals, n
