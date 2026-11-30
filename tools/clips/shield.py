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

# where the palm bone stands from the middle of flame and tip (camera frame, m), the way it faces, its elbow
OFFSET = (0.0786, -0.0126, 0.0631)
FINGERS, PALMAR, HINT = (-0.7766, 0.5960, -0.2043), (-0.0795, -0.4143, -0.9066), (0.9, -0.3, -0.1)
# fingers together, gently curled; the thumb alongside the index
CURLS = {1: (24, 26, 16), 2: (32, 42, 24), 3: (34, 44, 26), 4: (36, 46, 26), 5: (38, 46, 28)}
SPREADS = {1: -10, 2: 5, 3: 1, 4: -4, 5: -9}


def fit(style, left):
    """(hand, report). style: Tools; left: the left hand as it finally holds the lit Crickent."""
    import frame_check as fc
    rig, probe = style.rig, style.probe
    pose = style.tool_pose(left, style.light_grip)
    flame = rig.to_cam(pose[0] + preview.q2m(pose[1]) @ sc.NOZZLE + style.up * 0.010)
    mid = 0.5 * (flame + rig.to_cam(np.asarray(style.tip_light)))
    f, p = sc.nrm(np.array(FINGERS)), sc.nrm(np.array(PALMAR))
    h = sc.Hand(mid + np.array(OFFSET), f, p, HINT, dict(CURLS), dict(SPREADS))
    d = mid - h.pos
    cross = []
    for k, hm in enumerate(probe.hands):
        V = probe.verts({"L": left, "R": h})[k]
        cross.append(fc.hands_crossing(V, hm, fc.arm_sides(hm), np.asarray(hm.labels))[0])
    V = probe.verts({"R": h})[probe.ref]
    R = fc.arm_sides(probe.hands[probe.ref]) == "R"
    near = np.linalg.norm((V[R] * choreo.SQ - rig.cam_pos) @ rig.cam_axes - flame, axis=1).min()
    return h, dict(along_cm=round(float(d @ f) * 100, 1), out_cm=round(float(d @ p) * 100, 1), side_cm=round(float(d @ np.cross(f, p)) * 100, 1),
                   flame_cm=round(float(near) * 100, 1), wrist=[float(x) for x in style.wrist("R", h)], cross_mm=round(max(cross) * 1000, 1))
