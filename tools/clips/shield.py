"""The shield: the right hand cupped round the flame, the tip and the flame over the middle of its palm.

2026-11-29 (Joel: "too close to the screen ... the end of the cig and the lighter in the center of the palm", and the flame's
light was not on the hand): the fitted pose before had the flame over the palm too, but its palm faced straight left, so the
eye saw the thumb and the back of a hand 1-9 cm nearer than the flame and the lit side was edge on. This one stands past the tip,
its palm turned back to the flame and the eye: 1.7x the lit glove in view, the nearest of it 13 cm off (11), a straighter
wrist, the elbow out to the side. Searched on the skin for: the flame over the palm (along 8, out 6 cm), the lit glove seen, the palm's
middle behind the tip in the view, no contact on three gloves; then picked by eye. The searches before it are in git history
(up to 65d4ac6). Rejected by Joel: a closed fist, palm-up bowls, an open upright hand.
"""
import numpy as np

import choreo
import preview
import style_classic as sc

# 2026-11-30: Joel's photo (.work/pass9/ref/shield_ref2.png: a hand beside the flame, its fingers stacked and closing round the front, the thumb
# along the top) and his arrow (rolled forward and down over the lighter hand), then the fingers opened a little. Fitted with the wrist as a hard
# limit (true bend 15 deg, forearm twist 8: "make sure the wrist is not tweaking"). Rejected before it: fingers closed into each other, a flat hand
# above the lighter hand, an upright palm beside it, a 75 deg wrist.
# where the palm bone stands from the middle of flame and tip (camera frame, m), the way it faces, its elbow
# 2026-12-06 (Joel's flame capture, build 21: the flame came back only with the hands hidden): the game draws the cigarette at its true
# length (TrueLength), so the tip and the flame stand ~10% farther from the eye than the squashed hands; the fingers here were only ~8 mm behind
# the flame and came out in front of it. Moved 3 / -9 / 12 mm and turned 8 deg about the up axis (.work/pass19/lab c4.py): every point of the
# flame column (55 mm, +-11 mm) is in front of the hand by 2 cm or more at the game's depth (flame_cover 669 -> 0), no hands crossing on any
# glove, wrist 20/20/2. The fingers and the elbow hint are unchanged. Before: OFFSET (0.1089, -0.0402, 0.0733), FINGERS (-0.8084, 0.5881,
# 0.0248), PALMAR (-0.453, -0.5947, -0.6642).
OFFSET = (0.1122, -0.0496, 0.0854)
FINGERS, PALMAR, HINT = (-0.7792, 0.6103, 0.1424), (-0.5598, -0.5756, -0.5961), (0.874, -0.389, -0.291)
# each finger a finger's width from the next (19 to 23 mm joint to joint), the thumb along the top of the index
CURLS = {1: (28.2, 26.4, 8.9), 2: (45.2, 43.0, 21.0), 3: (45.0, 45.0, 21.0), 4: (46.4, 47.0, 21.0), 5: (43.1, 47.0, 23.0)}
SPREADS = {1: -5.9, 2: 18.6, 3: 20.0, 4: 3.0, 5: -16.3}
THUMB_Y = -8.4


def fit(style, left):
    """(hand, report). style: Tools; left: the left hand as it finally holds the lit Crickent."""
    import frame_check as fc
    rig, probe = style.rig, style.probe
    pose = style.tool_pose(left, style.light_grip)
    flame = rig.to_cam(pose[0] + preview.q2m(pose[1]) @ sc.NOZZLE + style.up * 0.010)
    mid = 0.5 * (flame + rig.to_cam(np.asarray(style.tip_light)))
    f, p = sc.nrm(np.array(FINGERS)), sc.nrm(np.array(PALMAR))
    h = sc.Hand(mid + np.array(OFFSET), f, p, HINT, dict(CURLS), dict(SPREADS), THUMB_Y)
    d = mid - h.pos
    cross = []
    for k, hm in enumerate(probe.hands):
        V = probe.verts({"L": left, "R": h})[k]
        cross.append(fc.hands_crossing(V, hm, fc.arm_sides(hm), np.asarray(hm.labels))[0])
    V = probe.verts({"R": h})[probe.ref]
    R = fc.arm_sides(probe.hands[probe.ref]) == "R"
    near = np.linalg.norm((V[R] * choreo.SQ - rig.cam_pos) @ rig.cam_axes - flame, axis=1).min()
    return h, dict(flame_cover=flame_cover(style, h), along_cm=round(float(d @ f) * 100, 1), out_cm=round(float(d @ p) * 100, 1), side_cm=round(float(d @ np.cross(f, p)) * 100, 1),
                   flame_cm=round(float(near) * 100, 1), wrist=[float(x) for x in style.wrist("R", h)], cross_mm=round(max(cross) * 1000, 1))


GAME_DEPTH = 1.10       # the game draws the lit tip and the flame this much farther from the eye than the squashed hands (true length)


def flame_cover(style, h, half=0.011, behind=0.02):
    """Right-hand skin points that hide the flame from the eye in game: within `half` of the flame column (from 15 mm under the lit tip to 40 mm
    over it, along the camera's up) on screen, and not at least `behind` farther from the eye than the flame as the game draws it. 0: the
    whole flame is seen (Joel's capture 2026-12-06: the shield's fingers in front of it). Reference glove."""
    import frame_check as fc
    rig, probe = style.rig, style.probe
    if probe is None:
        return 0
    tip = np.asarray(style.tip_light_cam(), float)
    up = np.asarray(rig.dir_to_cam(np.asarray(style.up, float)), float) if hasattr(rig, "dir_to_cam") else np.array([0.0, 1.0, 0.0])
    up = up / np.linalg.norm(up)
    P = np.array([tip + up * d for d in np.linspace(-0.015, 0.040, 12)]) * np.array([1.0, 1.0, GAME_DEPTH])
    hm = probe.hands[probe.ref]
    V = probe.verts({"R": h})[probe.ref][fc.arm_sides(hm) == "R"]
    C = (V * choreo.SQ - rig.cam_pos) @ rig.cam_axes
    C = C[C[:, 2] > 0.03]
    s = C[:, :2] / C[:, 2:3]
    n = 0
    for p in P:
        d = np.linalg.norm(s - p[:2] / p[2], axis=1) * p[2]
        n += int(((d < half) & (C[:, 2] < p[2] + behind)).sum())
    return n
