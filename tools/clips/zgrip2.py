"""Joel's Zibbo photo grip, as a pose (2026-12-05, .work/pass18/ref/zibbo_grip_ref.png): the hinge side against the palm, the case's height
across the hand (index to little), its broad front face in the curl of the fingers, all four wrapped across it from the hinge side, pads on
it, every knuckle bent; its back face free; the thumb on top over the wheel. Build 15's seat held it deep in the fist, raised 14 mm: the
middle / ring / little closed to a full fist under it touching nothing and the index pressed on its base (zgrip.py / CLAUDE.md).

Zibbo frame (tools.json): x across the case (hinge +x, wheel -x), y through it (thickness 12.8 mm), z down (top -0.008, bottom +0.032).
Palm frame: fingers -X, palmar -Y. The case stays where fit_light aimed it (under the tip); the palm is solved round it.

fit(style, h, grip, spots, keep_local) -> (hand, grip, report)."""
import itertools

import numpy as np

import choreo
import rigfk
import zgrip

PHOTO_FULL = {1: (-22.0, 24.0, 40.0), **zgrip.PHOTO}


def q_from_cols(x, y, z):
    M = np.stack([x, y, z], axis=1)
    t = np.trace(M)
    if t > 0:
        s = np.sqrt(t + 1.0) * 2
        return rigfk.qnorm(np.array([(M[2, 1] - M[1, 2]) / s, (M[0, 2] - M[2, 0]) / s, (M[1, 0] - M[0, 1]) / s, 0.25 * s]))
    i = int(np.argmax(np.diag(M)))
    j, k = (i + 1) % 3, (i + 2) % 3
    s = np.sqrt(1.0 + M[i, i] - M[j, j] - M[k, k]) * 2
    q = np.zeros(4)
    q[i] = 0.25 * s
    q[j] = (M[j, i] + M[i, j]) / s
    q[k] = (M[k, i] + M[i, k]) / s
    q[3] = (M[k, j] - M[j, k]) / s
    return rigfk.qnorm(q)


def designs():
    """Tool-in-palm rotations: tool +x (hinge) -> palm +Y (into the palm), tool z (down the case) -> +-Z (across the hand), tool y -> the rest."""
    out = []
    for sx, sz, sy in itertools.product((1.0, -1.0), (1.0, -1.0), (1.0, -1.0)):
        if True:
            # (sx -1: the wheel side toward the palm and the thumb, where the thumb's jobs are: the lid's free end and the wheel)
            tx = np.array([0.0, sx, 0.0])
            tz = np.array([0.0, 0.0, sz])
            ty = np.cross(tz, tx) * sy
            if np.linalg.det(np.stack([tx, ty, tz], axis=1)) < 0:
                continue
            out.append(((sx, sz, sy), q_from_cols(tx, ty, tz)))
    return out


def arm_cost(hh):
    """The left forearm, from the wrist, should run down and to the LEFT of the screen (the left arm comes up from the left): its direction is
    about the reverse of the palm's finger direction (camera frame: x right, y up)."""
    f = np.asarray(hh.fingers, float)
    f = f / max(float(np.linalg.norm(f)), 1e-9)
    return 300.0 * max(0.0, -float(f[0]) + 0.25) + 100.0 * max(0.0, -float(f[1]) + 0.2)


def view_cost(style, hh, tool, pose):
    """How the hold looks from the eye (Joel's build 20 screenshot, 2026-12-05: the left forearm came in from the RIGHT of the screen and the
    back of the fist hid the case): the palm left of the case on screen (the left arm from the left), the case not hidden behind the hand,
    the fist below the case's top. Returns (cost, detail)."""
    rig = style.rig
    parts = style.parts_root(tool, {}, pose, merge=True)[0][0]
    case = np.array([rig.to_cam(p) for p in parts[:: max(1, len(parts) // 60)]])
    hand = np.asarray(style.hand_points_cam("L", hh), float)
    cc = case.mean(axis=0)
    # screen position (x / z, y / z)
    scr = lambda P: np.stack([P[:, 0] / np.maximum(P[:, 2], 1e-3), P[:, 1] / np.maximum(P[:, 2], 1e-3)], axis=1)
    sc, sh = scr(case), scr(hand)
    arm_right = arm_cost(hh) / 300.0
    # a case point is hidden when some hand point lies within ~1.5 deg of it on screen and nearer the eye
    d = np.linalg.norm(sc[:, None, :] - sh[None, :, :], axis=2)
    nearer = hand[None, :, 2] < case[:, None, 2]
    hidden = float(np.mean(((d < 0.026) & nearer).any(axis=1)))
    top = float(np.max(sc[:, 1]))
    above = float(np.mean(np.maximum(0.0, sh[:, 1] - top)))
    cost = 400.0 * arm_right + 60.0 * hidden + 300.0 * above
    return cost, {"arm from the right": round(arm_right, 3), "case hidden": round(hidden, 2), "hand above the case top": round(above, 3)}


def wrist_cost(style, hh):
    """The wrist as a person holds a lighter up to their face: flex under 50, sideways under 25, twist under 60 (deg), then steeply."""
    fl, dv, tw = (abs(float(x)) for x in style.wrist("L", hh))
    return 3.0 * max(0.0, fl - 50.0) + 6.0 * max(0.0, dv - 25.0) + 2.0 * max(0.0, tw - 60.0)


def fit(style, h, grip, spots, keep_local=(), keep_min=0.018, tool="zibbo", top=20, nozzle=None, above=0.024):
    """Cached by its inputs (in memory and in the fit cache): every Zibbo light-up of every grip asks the same question, and the search is
    ~10 minutes (build 19 ran it 9 times)."""
    import grasp
    key = grasp._key("zgrip2 v3", tool, h, np.asarray(grip[0]), np.asarray(grip[1]),
                     [(np.asarray(p_, float), np.asarray(n_, float)) for p_, n_ in spots], [np.asarray(p_, float) for p_ in keep_local],
                     keep_min, top, np.zeros(3) if nozzle is None else np.asarray(nozzle, float), above, grasp.Probe.SQUASH,
                     len(style.probe.hands))
    memo = style.__dict__.setdefault("_zgrip2", {})
    if key not in memo:
        memo[key] = grasp._cached(key, lambda: _fit(style, h, grip, spots, keep_local, keep_min, tool, top, nozzle, above))
    return memo[key]


def _fit(style, h, grip, spots, keep_local=(), keep_min=0.018, tool="zibbo", top=20, nozzle=None, above=0.024):
    probe = style.probe
    pos, rot = style.tool_pose(h, grip)
    tree = zgrip.case_tree(style, tool, (pos, rot))
    rows = []
    # where the case's centre sits in the palm frame: out toward the fingers, a hand's thickness in front of the palm
    for (key, q0), x, y, z, a, b in itertools.product(designs(), (-0.095, -0.105, -0.115, -0.125), (-0.028, -0.036, -0.044),
                                                     (-0.03, -0.015, 0.0, 0.015), (-15.0, 0.0, 15.0), (-15.0, 0.0, 15.0)):
        q = rigfk.qmul(rigfk.qmul(q0, rigfk.qaxis((0.0, 1.0, 0.0), a)), rigfk.qaxis((1.0, 0.0, 0.0), b))
        centre_tool = np.array([0.0, 0.0, 0.012])                 # the case body's middle, tool frame
        g = (np.array([x, y, z]) - rigfk.qrot(q, centre_tool), q)
        palm = style.palm_from_prop(pos, rot, g)
        hh = style.hand_from_palm("L", *palm, {**dict(h.curls), **zgrip.PHOTO}, dict(h.spreads), thumb_y=h.thumb_y, hint=h.hint)
        fc, det = zgrip.finger_cost(style, tree, hh)
        rows.append((fc + 0.5 * style.cost("L", hh), (key, x, y, z, a, b), hh, g, det))
    rows.sort(key=lambda r: r[0])
    keep = np.asarray([style.tool_point((pos, rot), p) for p in keep_local], float) if len(keep_local) else None
    best, tried = None, []
    for pre, desc, hh, g, det in rows[:top]:
        if nozzle is not None:
            # the lighter re-aimed for this grip (its flame still under the tip): the wrist the person would use, not one forced by the old aim
            (pos_n, rot_n), hh = style.fit_light(nozzle, above, grip=g, curls={**dict(h.curls), **PHOTO_FULL}, thumb_y=h.thumb_y, extra=arm_cost)
            pos, rot = pos_n, rot_n
            tree = zgrip.case_tree(style, tool, (pos, rot))
            keep = np.asarray([style.tool_point((pos, rot), p) for p in keep_local], float) if len(keep_local) else None
        hs, gs = style.seat(tool, hh, g, {}, f"{tool} photo try")
        closure = style.reports["seat"][f"{tool} photo try"]["fingers (closure, mm)"]
        gaps = {d: (v[1] if v else 99.0) for d, v in closure.items()}
        fists = sum(1 for d, v in closure.items() if v and v[0] >= 1.25)          # clenched past the case: touched nothing
        knuckle = float(hs.curls[2][0])
        near = 0.0
        if keep is not None:
            pts = np.asarray(style.hand_points_cam("L", hs)[9:17])
            near = float(np.min(np.linalg.norm(pts[:, None, :] - keep[None, :, :], axis=2)))
        reach = style.natural_reach(hs, (pos, rot), spots)
        # the thumb's real job is the wheel (the last two spots: on it, the end of the roll): those count double
        miss = max(max(r_[0] for r_ in reach[:-2]), 2.0 * max(r_[0] for r_ in reach[-2:])) if len(reach) > 2 else max(r_[0] for r_ in reach)
        bend = sum(r_[1] for r_ in reach) / len(reach)
        score = (sum(min(gaps[d], 20.0) * w for d, w in ((2, 1.0), (3, 1.0), (4, 1.0), (5, 0.5))) + 15.0 * fists
                 + 0.6 * max(0.0, 40.0 - knuckle) + 2000.0 * max(0.0, keep_min - near) + miss + bend + 0.5 * style.cost("L", hs)
                 + wrist_cost(style, hs) + view_cost(style, hs, tool, (pos, rot))[0])
        tried.append((round(score, 1), desc, {d: round(v, 1) for d, v in gaps.items()}, fists, round(knuckle), round(miss, 1),
                      [round(float(v)) for v in style.wrist("L", hs)], view_cost(style, hs, tool, (pos, rot))[1]))
        if best is None or score < best[0]:
            best = (score, hs, gs, desc, gaps, fists, knuckle, reach, near, (pos, rot))
    score, hs, gs, desc, gaps, fists, knuckle, reach, near, pose = best
    report = {"design (case down, face), x y z mm, turn": [desc[0], round(desc[1] * 1000), round(desc[2] * 1000), round(desc[3] * 1000), desc[4], desc[5]],
              "finger gap mm": {d: round(v, 1) for d, v in gaps.items()}, "clenched past it": fists, "index knuckle": round(knuckle),
              "thumb miss mm (bend)": [(round(m, 1), round(b_)) for m, b_ in reach], "index to lid / flame mm": round(near * 1000, 1),
              "wrist": [round(float(v)) for v in style.wrist("L", hs)], "tried": sorted(tried)[:8]}
    report["view"] = view_cost(style, hs, tool, pose)[1]
    report["tool pose"] = pose
    return hs, gs, report
