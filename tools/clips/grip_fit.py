"""Fit the pinch and cupped cigarette grips on the glove skin (Joel, 2026-11-27; audit .work/audit27/before.txt).

Before: style_tools.cig_grips built both from BONE points (the index tip bone, the thumb's last bone), so on the glove:
  pinch   floated on 100% of frames: only the index touched (0.7-1.2 cm), the thumb never, the thinnest glove nothing;
          and the filter end sat 1.8 cm BEHIND the pinch, back by the index knuckle ("smoking through the knuckle")
  cupped  floated on 100% of frames: only the index tip touched, 2.5-3.2 mm INSIDE the cigarette

Now, for each grip, on the default glove (then checked on the thickest and the thinnest):
  1. the index pad: the distal phalanx's skin vertex furthest toward the thumb (the side that meets it)
  2. the shaft pressed PRESS into that pad, its axis across the pinch line (a cigarette lies between two pads, never
     along them): pinch - the lit end out the back of the hand, the filter on the palm side, FREE of it past the pads
     toward the face; cupped - the lit end turned back into the hollow of the curled fingers, the filter FREE past the
     fingertips
  3. the thumb pad pressed PRESS onto the far side of the shaft (a grid over its abduction and three joints, moderate
     bends preferred)
  4. the middle, ring and little fingers must stay out of the shaft (reported); every glove's press reported

    python -I tools/clips/grip_fit.py --spt H:/SPT4.1.X
Prints each grip as cig_grips returns it (grip offset in the palm frame, curls, thumb_y) to paste into style_tools."""
import argparse
import itertools
import os
import sys
import types

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import choreo        # noqa: E402
import cliplib       # noqa: E402
import fit           # noqa: E402
import handset       # noqa: E402
import lab           # noqa: E402
import preview       # noqa: E402
import rigfk         # noqa: E402
import UnityPy       # noqa: E402
from author import BASE                                     # noqa: E402
from grip_deep import LENGTH, RADIUS                        # noqa: E402
from style_classic import Style, rot_z                      # noqa: E402

PRESS = float(os.environ.get("GRIP_PRESS", "0.0012"))
PINCH_OUT = float(os.environ.get("PINCH_OUT", "0.6"))
LIPS_AT = 0.006       # the lips hold the filter this far in (style_classic.mouth)
FAR_TOUCH = 0.040     # no finger may touch the shaft further along than this (the ember side)
LIPS_FREE = 0.012     # nor this close to the filter end (the lips' side)
FREE = float(os.environ.get("GRIP_FREE", "0.013"))     # filter past the pads, toward the lips
GRIPS = {
    # index / middle / ring / little curls kept from the old grips (the hand shapes Joel saw); the thumb is refitted
    "pinch": {2: (30, 46, 30), 3: (56, 70, 44), 4: (64, 74, 46), 5: (68, 74, 44)},
    "cupped": {2: (32, 50, 34), 3: (40, 58, 40), 4: (46, 62, 42), 5: (52, 64, 42)},
}


def nrm(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def sdf(local):
    return fit.capsule_sd(local, RADIUS, 0.0, LENGTH)


class Hands:
    def __init__(self, spt, rig):
        self.rig = rig
        self.scenes = {}
        for rel in (handset.DEFAULT, handset.FIT[0], handset.THIN[0]):
            hm = handset.load(spt, [rel])[0]
            self.scenes[hm.name] = types.SimpleNamespace(rig=rig, hands=hm.mesh)
        self.default = handset.DEFAULT.split("/")[0]

    def digit(self, glove, d, palm_m, curls, ty=0.0):
        fs = fit.FingerSkin(self.scenes[glove], "R", d)
        rots = choreo.finger_rotations(self.rig, "R", {d: curls}, thumb_y=ty if d == 1 else 0.0)
        q = [rots[p] for p in fs.paths]
        v, seg = fs.skin(palm_m, q)
        m = palm_m
        for p, qq in zip(fs.paths, q):
            m = m @ preview.trs(self.rig.rest[p][0], qq, np.ones(3))
        return v, seg, m


def fit_grip(rig, style, hands, name, curls):
    h = style.relax
    pp, pr = rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar)
    palm_m = preview.trs(pp, pr, np.ones(3))
    M = preview.q2m(pr)
    palmar = -M[:, 1]                                    # palm side (the rig: palmar -Y)
    g = hands.default
    iv, iseg, im = hands.digit(g, 2, palm_m, curls[2])
    distal = iv[iseg == 2]
    # the HAND's pointing direction (the palm's -X). 2026-11-27: this was the index's last bone, which on a curled finger
    # points back toward the palm: both fits came out reversed (cupped lit end 4.5 cm out past the fingertips, the pinch's
    # back toward the wrist), and the check below used the same wrong vector so it passed
    tip_dir = nrm(-M[:, 0])
    # the thumb's tip bone with a loose opposed thumb: where the pinch line points
    tv, tseg, tm = hands.digit(g, 1, palm_m, (0, 20, 20), -20.0)
    thumb_mid = tv[tseg == 2].mean(0)
    n = nrm(thumb_mid - distal.mean(0))                # index pad -> thumb pad: the pinch line
    if name == "cupped":
        # the thumb opposes the index from the palm side; the loose thumb's line ran half along the fingers and, kept
        # across, flipped the cigarette lit end OUT past the fingertips (2026-11-27 render): use the palm side, square
        # to the index's last bone
        # between the thumb pad and the THUMB SIDE of the index fingertip (the palm side left the thumb 21 mm short):
        # the pinch line runs across the hand, toward the thumb, square to the index's last bone
        side = M[:, 2] * np.sign(float((thumb_mid - distal.mean(0)) @ M[:, 2]))
        n = nrm(side - tip_dir * float(side @ tip_dir))
    pad = distal[np.argmax((distal - distal.mean(0)) @ n)]
    if name == "pinch":
        # lit end out past the fingertips and away from the back of the hand, the filter free on the palm side (straight
        # out the back ran the shaft along the curled index: it touched 5-7 cm along, by the ember)
        want = nrm(tip_dir * PINCH_OUT - palmar * (1.0 - PINCH_OUT))
    else:
        want = nrm(-tip_dir * 0.75 + palmar * 0.65)      # lit end back into the cup
    A = nrm(want - n * float(want @ n))                  # across the pinch line
    if name == "cupped" and float(A @ -tip_dir) < 0.5:
        raise ValueError(f"cupped: the lit end must turn back into the palm (axis . back = {float(A @ -tip_dir):.2f})")
    # independent check in the palm's own frame (fingers -X, palm side -Y), not through tip_dir: a wrong tip_dir once
    # reversed both grips and passed the check above
    A_palm = M.T @ A
    if name == "pinch" and not (A_palm[0] < -0.4):
        raise ValueError(f"pinch: the lit end must point out past the fingertips (palm-frame axis {np.round(A_palm, 2)})")
    if name == "cupped" and not (A_palm[0] > 0.4 and A_palm[1] < 0.0):
        raise ValueError(f"cupped: the lit end must point back into the palm (palm-frame axis {np.round(A_palm, 2)})")
    C = pad + n * (RADIUS - PRESS)                       # shaft centre, pressed PRESS into the index pad
    rot = rot_z(A, nrm(np.cross(A, n)))
    # the curved fingertip round that vertex digs in deeper: settle the shaft along the pinch line until the index's
    # DEEPEST skin vertex presses exactly PRESS
    for _ in range(6):
        origin = C - A * FREE
        pen_i = float(-sdf(fit.to_local(iv, origin, rot)).min())
        if abs(pen_i - PRESS) < 0.0001:
            break
        C = C + n * (pen_i - PRESS)
    origin = C - A * FREE                                # the filter end, FREE past the pads
    # the thumb pad onto the far side of the shaft
    target = C + n * RADIUS
    best = None
    top = []
    for ty, a, b, c in itertools.product(range(-50, 41, 6), range(-40, 41, 6), range(-10, 61, 6), range(-10, 61, 6)):
        v, seg, m = hands.digit(g, 1, palm_m, (a, b, c), float(ty))
        loc = fit.to_local(v, origin, rot)
        pen = float(-sdf(loc).min())
        padp = (m @ np.array([-0.02, 0, 0, 1.0]))[:3]
        miss = float(np.linalg.norm(padp - target))
        # no thumb on the first LIPS_FREE of the filter (the lips' side: the cupped thumb lay along it to the filter end, at
        # the mouth and over the mouthpiece in every drag)
        sdv = sdf(loc)
        near_end = float(np.max(np.where(sdv < 0.0015, np.maximum(0.0, LIPS_FREE - loc[:, 2]), 0.0)))
        score = 300 * abs(pen - PRESS) + 200 * near_end + miss + 0.00015 * (max(0, b - 45) + max(0, c - 45)) + 0.0001 * abs(b - c)
        if best is None or score < best[0]:
            best = (score, (ty, a, b, c), pen, miss)
        top.append((score, (ty, a, b, c), pen, miss))
    # the 40 best on the default glove re-scored on every glove: press near PRESS on each and nothing on the lips' side of
    # the filter (the default-only fit put the thinnest glove's thumb on the filter end, 2.7 mm deep)
    top.sort(key=lambda x: x[0])
    rescored = []
    for score, (ty_, a_, b_, c_), pen_, miss_ in top[:40]:
        extra = 0.0
        for glove in hands.scenes:
            v, _, _ = hands.digit(glove, 1, palm_m, (a_, b_, c_), float(ty_))
            loc = fit.to_local(v, origin, rot)
            sdv = sdf(loc)
            extra += 100 * max(0.0, float(-sdv.min()) - 0.003) + 200 * float(np.max(np.where(sdv < 0.0015, np.maximum(0.0, LIPS_FREE - loc[:, 2]), 0.0)))
        rescored.append((score + extra, (ty_, a_, b_, c_), pen_, miss_))
    best = min(rescored, key=lambda x: x[0])
    ty, a, b, c = best[1]
    curls = {1: (a, b, c), **curls}
    report = {}
    for glove in hands.scenes:
        row = {}
        lips_clear = 1.0
        for d in range(1, 6):
            v, _, _ = hands.digit(glove, d, palm_m, curls[d], float(ty))
            loc = fit.to_local(v, origin, rot)
            sd = sdf(loc)
            touch = loc[sd < 0.0015, 2]
            row[d] = (round(float(-sd.min()) * 1000, 1), (round(float(touch.min()) * 100, 1), round(float(touch.max()) * 100, 1)) if len(touch) else None)
            lips_clear = min(lips_clear, float(np.linalg.norm(loc - np.array([0.0, 0.0, LIPS_AT]), axis=1).min()))
        row["lips clear mm"] = round(lips_clear * 1000, 1)
        report[glove] = row
    far = max((r[d][1][1] for r in report.values() for d in range(1, 6) if r[d][1] is not None), default=0.0)
    if far > FAR_TOUCH * 100:
        raise ValueError(f"a finger touches the shaft {far:.1f} cm along (the ember side): {report}")
    off_pos, off_rot = choreo.relative(pp, pr, origin, rot)
    return (off_pos, off_rot), curls, float(ty), report, best


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    args = ap.parse_args()
    rest, parent = rigfk.load_rig(args.spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    env = UnityPy.load(BASE)
    objs = {o.read_typetree()["m_Name"]: o for o in env.objects if o.type.name == "AnimationClip"}
    t = objs["smoker_smoke_1"].read_typetree()
    ref = rigfk.Pose(rest, parent, cliplib.channels(t, paths), cliplib.decode(t)[1].copy())
    rig = choreo.Rig(rest, parent, ref, 0)
    style = Style(rig)
    hands = Hands(args.spt, rig)
    for name, curls in GRIPS.items():
        # the pinch also tries more closed index shapes (a real pinch curls the index pad round toward the thumb): the
        # one whose thumb meets the shaft best wins
        if os.environ.get("GRIP_ONLY") and os.environ.get("GRIP_ONLY") != name:
            continue
        variants = {"pinch": [curls[2], (35, 55, 35), (40, 62, 38), (45, 68, 40), (30, 60, 40), (50, 60, 30)],
                    "cupped": [curls[2], (38, 58, 38), (44, 64, 40), (28, 44, 30), (36, 50, 20), (40, 40, 30)]}[name]
        results = []
        for iv in variants:
            try:
                r = fit_grip(rig, style, hands, name, {**curls, 2: iv})
            except ValueError as e:
                print(f"  {name} index {iv}: {e}", flush=True)
                continue
            print(f"  {name} index {iv}: thumb press {r[4][2] * 1000:.1f} mm, pad {r[4][3] * 1000:.1f} mm off", flush=True)
            results.append(r)
        (op, oq), cu, ty, report, best = min(results, key=lambda r: r[4][0])
        print(f"{name}: thumb pad {best[3] * 1000:.1f} mm from its spot, press (mm, + = into the paper) per glove, digit 1..5: {report}")
        print(f"  \"{name}\": ((np.array([{op[0]:.5f}, {op[1]:.5f}, {op[2]:.5f}]), np.array([{oq[0]:.5f}, {oq[1]:.5f}, {oq[2]:.5f}, {oq[3]:.5f}])), "
              f"{ {k: tuple(int(x) for x in v) for k, v in cu.items()} }, {ty:.1f}),", flush=True)


if __name__ == "__main__":
    main()
