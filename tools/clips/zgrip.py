"""Joel's Zibbo grip (2026-12-05 photo, .work/pass18/ref/zibbo_grip_ref.png): the case stands upright out in the fingers, all four curled from
the knuckle round its front and their pads on it, its back against the base of the thumb, the thumb on top for the lid flick and the roll
down the wheel. Build 15's seat pressed the case deep in the fist against the index's base (no knuckle bend fitted: the index could only hook
its tip), build 17's floated it.

seat(style, h, grip, spots, tool) searches where the case sits in the hand (the case itself stays where fit_light aimed it; the palm is solved
round it): stage 1, every candidate scored on the fingers alone in the photo's curl (cheap); stage 2, the best ones on the thumb's natural
reach of its jobs (the existing natural_reach). Returns (hand, grip, report)."""
import itertools

import numpy as np
from scipy.spatial import cKDTree

import choreo
import rigfk

# the photo's fingers, MCP / PIP / DIP (deg): every knuckle bent, the middle joints most, the tips gently
PHOTO = {2: (50.0, 65.0, 40.0), 3: (55.0, 70.0, 40.0), 4: (60.0, 70.0, 40.0), 5: (60.0, 65.0, 40.0)}
HALF = 0.0085          # bone line to glove surface, about
WEIGHT = {2: 1.0, 3: 1.0, 4: 1.0, 5: 0.5}


def case_tree(style, tool, pose):
    pts = []
    for v, t in style.parts_root(tool, {}, pose, merge=True):
        a, b, c = v[t[:, 0]], v[t[:, 1]], v[t[:, 2]]
        for i, j in itertools.product(range(7), range(7)):
            if i + j <= 6:
                pts.append(a + (b - a) * (i / 6) + (c - a) * (j / 6))
    return cKDTree(np.concatenate(pts))


def finger_cost(style, tree, hh, curls=PHOTO):
    """mm: segments into the case (x3) + pads off it, per finger; and the per-finger detail."""
    rig = style.rig
    palm = (rig.to_root(hh.pos), choreo.palm_rotation(rig, hh.fingers, hh.palmar))
    fp = style.finger_points("L", *palm, {**dict(hh.curls), **curls})
    total, detail = 0.0, {}
    for k, d in enumerate((2, 3, 4, 5)):
        m, p, q = (np.asarray(x, float) for x in fp[3 * k:3 * k + 3])
        tip = q + (q - p) * 0.75
        dist, _ = tree.query(np.array([(m + p) / 2, p, (p + q) / 2, q, tip]))
        into = sum(max(0.0, HALF - float(x)) for x in dist[:3]) * 1000
        pad = min(abs(float(dist[3]) - HALF), abs(float(dist[4]) - HALF)) * 1000
        total += WEIGHT[d] * (3.0 * into + pad)
        detail[d] = (round(into, 1), round(pad, 1))
    return total, detail


def seat(style, h, grip, spots, tool="zibbo", keep=30):
    pos, rot = style.tool_pose(h, grip)
    tree = case_tree(style, tool, (pos, rot))
    rows = []
    for dx, dy, dz, roll in itertools.product((-0.045, -0.035, -0.025, -0.015, -0.005, 0.005), (-0.01, 0.0, 0.01, 0.02),
                                              (-0.02, -0.01, 0.0, 0.01, 0.02), (-60.0, -40.0, -20.0, 0.0, 20.0, 40.0, 60.0)):
        q = rigfk.qmul(grip[1], rigfk.qaxis((0.0, 0.0, 1.0), roll)) if roll else grip[1]
        g = (np.asarray(grip[0], float) + np.array([dx, dy, dz]), q)
        palm = style.palm_from_prop(pos, rot, g)
        hh = style.hand_from_palm("L", *palm, {**dict(h.curls), **PHOTO}, dict(h.spreads), thumb_y=h.thumb_y, hint=h.hint)
        fc, det = finger_cost(style, tree, hh)
        rows.append((fc + 0.5 * style.cost("L", hh), fc, (dx, dy, dz, roll), hh, g, det))
    rows.sort(key=lambda r: r[0])
    best = None
    for r in rows[:keep]:
        reach = style.natural_reach(r[3], (pos, rot), spots)
        miss = max(x[0] for x in reach)
        bend = sum(x[1] for x in reach) / len(reach)
        score = r[0] + miss + 1.0 * bend
        if best is None or score < best[0]:
            best = (score, r, reach)
    score, r, reach = best
    report = {"shift mm, roll": [round(x * 1000) for x in r[2][:3]] + [r[2][3]], "fingers (into mm, pad off mm)": r[5],
              "finger cost": round(r[1], 1), "thumb miss mm (bend)": [(round(m, 1), round(b)) for m, b in reach],
              "wrist": [round(float(x)) for x in style.wrist("L", r[3])]}
    return r[3], r[4], report
