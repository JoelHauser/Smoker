"""How comfortable can each grip's hand be at the lips? (stage 2 of the 2026-11-27 visual pass: the refitted pinch came to
the lips with a 125 deg forearm twist, the cupped with 47 deg of deviation, from grip_library.at_mouth's narrow lip
direction window). Searches the lip direction wide, the roll round the cigarette and the elbow hint; prints the best
wrists with and without the keep-it-out-of-the-view term, for the window at_mouth uses and a wide one.

    python -I tools/clips/mouth_probe.py --spt H:/SPT4.1.X
"""
import argparse
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import choreo     # noqa: E402
import cliplib    # noqa: E402
import rigfk      # noqa: E402
import UnityPy    # noqa: E402
from author import BASE                                          # noqa: E402
from style_classic import CIG_SPREAD, LIP_DIR_DRAG, Style, nrm   # noqa: E402
from style_tools import Tools                                    # noqa: E402

HINTS = [(0.75, -0.65, 0.05), (0.55, -0.82, 0.15), (0.9, -0.3, -0.3), (0.3, -0.9, 0.3), (0.95, 0.0, -0.3)]


LIPS_CLEAR = 0.024    # bone points this close to the lips: glove skin (~1-1.5 cm off the bone line) at the lips
DIR_FREE = 25.0       # degrees the grip's lip direction may differ from the V drag's before it costs


def lips_dir_cost(style, h, d):
    pts = np.asarray(style.hand_points_cam("R", h))
    from style_classic import MOUTH
    dmin = float(np.min(np.linalg.norm(pts - MOUTH, axis=1)))
    ang = float(np.degrees(np.arccos(np.clip(float(np.dot(nrm(d), nrm(LIP_DIR_DRAG))), -1.0, 1.0))))
    return 4000.0 * max(0.0, LIPS_CLEAR - dmin) + 1.0 * max(0.0, ang - DIR_FREE), dmin, ang


def search(style, grip, curls, sp, ty, dxs, dys, cover_w, cone=22.0, lips=False):
    views = [nrm(np.array(v)) * 0.6 for v in ((0.0, 0.0, 1.0), (-0.15, -0.12, 1.0), (0.15, -0.12, 1.0))]
    best = None
    for dx in dxs:
        for dy in dys:
            d = nrm(np.asarray(LIP_DIR_DRAG, float) + np.array([dx, dy, 0.0]))
            pos, rot = style.mouth(0.0, d)
            axis = rigfk.qrot(rot, np.array([0, 0, 1.0]))
            for roll in range(0, 360, 15):
                r = rigfk.qmul(rigfk.qaxis(axis, roll), rot)
                palm = style.palm_from_prop(pos, r, grip)
                for hint in HINTS:
                    h = style.hand_from_palm("R", *palm, curls, sp, ty, hint)
                    c = style.cost("R", h)
                    if best is not None and c >= best[0]:
                        continue
                    extra = (0.0, 0.0, 0.0)
                    if lips:
                        extra = lips_dir_cost(style, h, d)
                        c += extra[0]
                        if best is not None and c >= best[0]:
                            continue
                    if cover_w:
                        pts = style.hand_points_cam("R", h)
                        c += cover_w * sum(style.occludes(pts, v, cone, 0.0) for v in views)
                    if best is None or c < best[0]:
                        best = (c, [float(x) for x in style.wrist("R", h)], [round(float(x), 2) for x in d], roll, hint, h,
                                round(extra[1] * 1000, 1), round(extra[2], 1))
    return best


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
    narrow = ((-0.3, -0.15, 0.0, 0.15, 0.3, 0.45), (-0.5, -0.35, -0.2, -0.05, 0.1))
    wide = (tuple(np.linspace(-0.9, 0.9, 13)), tuple(np.linspace(-1.0, 0.5, 11)))
    views = [nrm(np.array(v)) * 0.6 for v in ((0.0, 0.0, 1.0), (-0.15, -0.12, 1.0), (0.15, -0.12, 1.0))]
    def cover(h, cone):
        pts = style.hand_points_cam("R", h)
        return round(sum(style.occludes(pts, v, cone, 0.0) for v in views), 1)
    for g, (grip, curls, ty) in Tools.GRIPS_FITTED.items():
        sp = {**CIG_SPREAD, **Tools.GRIP_SPREADS[g]}
        grip = (np.asarray(grip[0], float), np.asarray(grip[1], float))
        for cone, w in ((12.0, 40.0),):
            b = search(style, grip, curls, sp, ty, *wide, w, cone, lips=True)
            print(f"{g} wide + lips/direction terms, cone {cone}: wrist {b[1]}, lip dir {b[2]}, covers 12 deg {cover(b[5], 12.0)}, "
                  f"bones to the lips {b[6]} mm, {b[7]} deg off the V drag", flush=True)


if __name__ == "__main__":
    main()
