"""Refit the V cigarette grip (Joel, 2026-11-27: "the thumb obstructs the filter and looks awkward toward the camera";
audit .work/audit27/before.txt: index and middle held the cigarette from -0.2 to 1.9 cm from the filter END, so at every
drag the fingers sat 13-15 mm inside the mouth zone, and on the thickest glove the thumb tip was 2.4 mm into the filter
end on every frame).

    python -I tools/clips/grip_v.py --spt H:/SPT4.1.X [--shift 0.015]

1. The cigarette slides SHIFT along its own axis through the fingers (the hand doesn't change): index and middle then
   hold it at the filter/paper join and ~1.3 cm of filter reaches past them to the lips. Their press is re-measured on
   the default glove (the shaft is a cylinder there: it should not change).
2. The thumb is refitted on the THICKEST glove (handset.FIT[0]): its pad on the palm side of the middle finger's
   proximal phalanx as before, but with CLEAR of clearance from the cigarette (the old fit squeezed it 0.8 mm on the
   default glove, which put the thick glove 2.4 mm inside), and its joints kept moderate (a straight-ish thumb resting
   beside the shaft, not folded away).
Prints CIG_GRIP / CIG_CURLS[1] / CIG_THUMB_Y and the anchor (preview.CIG_ANCHOR = TrueLength.GripZ) to paste."""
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
from author import BASE                                                                      # noqa: E402
from grip_deep import LENGTH, RADIUS, joints, press                                          # noqa: E402
from style_classic import CIG_CURLS, CIG_GRIP, CIG_SPREAD, CIG_THUMB_Y, Style               # noqa: E402

CLEAR = 0.001


def thumb_fit(rig, mesh_scene, palm_m, cp, cr, target_cig):
    sdf = lambda local: fit.capsule_sd(local, RADIUS, 0.0, LENGTH)
    fs = fit.FingerSkin(mesh_scene, "R", 1)
    best = None
    for ty, a, b, c in itertools.product(range(int(CIG_THUMB_Y) - 20, int(CIG_THUMB_Y) + 31, 5), range(CIG_CURLS[1][0] - 25, CIG_CURLS[1][0] + 11, 5),
                                             range(CIG_CURLS[1][1] - 20, CIG_CURLS[1][1] + 11, 5), range(max(-10, CIG_CURLS[1][2] - 10), CIG_CURLS[1][2] + 31, 5)):
        rots = choreo.finger_rotations(rig, "R", {1: (a, b, c)}, thumb_y=ty)
        q = [rots[p] for p in fs.paths]
        verts, _ = fs.skin(palm_m, q)
        loc = fit.to_local(verts, cp, cr)
        sds = sdf(loc)
        sd = float(sds.min())
        # nothing of the thumb by the filter end (the mouth side): within 1.5 cm of the shaft's axis and short of 0.8 cm
        by_filter = float(np.max(np.where((np.hypot(loc[:, 0], loc[:, 1]) < 0.015) & (loc[:, 2] < 0.008), 0.008 - loc[:, 2], 0.0)))
        m = palm_m
        for p, qq in zip(fs.paths, q):
            m = m @ preview.trs(rig.rest[p][0], qq, np.ones(3))
        pad = (m @ np.array([-0.02, 0, 0, 1.0]))[:3]
        miss = float(np.linalg.norm(fit.to_local(pad[None], cp, cr)[0] - target_cig))
        # clear of the shaft by CLEAR; the pad near its rest spot; the two outer joints alike and moderate (a curled
        # tip joint over a straight middle one is the "folded" look)
        score = (400 * max(0.0, CLEAR - sd) + 50 * by_filter + miss + 0.0002 * abs(b - c)
                 + 0.0003 * max(0, c - 40))
        if best is None or score < best[0]:
            best = (score, (ty, a, b, c), sd, miss)
    return best


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    ap.add_argument("--shift", type=float, default=0.015)
    args = ap.parse_args()
    rest, parent = rigfk.load_rig(args.spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    env = UnityPy.load(BASE)
    objs = {o.read_typetree()["m_Name"]: o for o in env.objects if o.type.name == "AnimationClip"}
    trees = {n: objs[n].read_typetree() for n in ("smoker_smoke_1", "smoker_start")}
    decoded = {n: cliplib.decode(t) for n, t in trees.items()}
    chans = {n: cliplib.channels(t, paths) for n, t in trees.items()}
    ref = rigfk.Pose(rest, parent, chans["smoker_smoke_1"], decoded["smoker_smoke_1"][1].copy())
    rig = choreo.Rig(rest, parent, ref, 0)
    style = Style(rig)
    scene = lab.Scene(args.spt, BASE, rig, chans["smoker_start"])

    g0 = (np.asarray(CIG_GRIP[0], float), np.asarray(CIG_GRIP[1], float))
    axis = rigfk.qrot(g0[1], np.array([0.0, 0.0, 1.0]))        # filter -> tip, palm frame
    g1 = (g0[0] - axis * args.shift, g0[1])
    print("press mm before:", {d: round(v * 1000, 1) for d, v in press(scene, style, CIG_CURLS, CIG_SPREAD, g0).items()})
    print("press mm after: ", {d: round(v * 1000, 1) for d, v in press(scene, style, CIG_CURLS, CIG_SPREAD, g1).items()})

    h = style.relax
    pp, pr = rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar)
    palm_m = preview.trs(pp, pr, np.ones(3))
    cp, cr = choreo.attach(rig, pp, pr, *g1)
    # the thumb's own rest: where the CURRENT thumb's pad is (its shape is natural; it only squeezed the shaft): the
    # nearest pose to it that clears the shaft on the thickest glove and keeps off the filter end
    fs0 = fit.FingerSkin(scene, "R", 1)
    rots0 = choreo.finger_rotations(rig, "R", {1: CIG_CURLS[1]}, thumb_y=CIG_THUMB_Y)
    m = palm_m
    for p_, qq in zip(fs0.paths, [rots0[p_] for p_ in fs0.paths]):
        m = m @ preview.trs(rig.rest[p_][0], qq, np.ones(3))
    pad0 = (m @ np.array([-0.02, 0, 0, 1.0]))[:3]
    target_palm = rigfk.qrot(choreo.qinv(pr), pad0 - pp)
    target_cig = fit.to_local((pp + rigfk.qrot(pr, target_palm))[None], cp, cr)[0]
    results = {}
    for rel in (handset.FIT[0], handset.DEFAULT, handset.THIN[0]):
        hm = handset.load(args.spt, [rel])[0]
        results[hm.name] = types.SimpleNamespace(rig=rig, hands=hm.mesh)
    thick = handset.FIT[0].split("/")[0]
    best = thumb_fit(rig, results[thick], palm_m, cp, cr, target_cig)
    ty, a, b, c = best[1]
    print(f"thumb target {fit.to_local((pp + rigfk.qrot(pr, target_palm))[None], cp, cr)[0] * 100} cm (cigarette frame)")
    print(f"thumb fitted on {thick}: thumb_y {ty}, curls ({a}, {b}, {c}); clearance {best[2] * 1000:.1f} mm, pad {best[3] * 1000:.1f} mm "
          f"from its spot (old: thumb_y {CIG_THUMB_Y}, curls {CIG_CURLS[1]})")
    sdf = lambda local: fit.capsule_sd(local, RADIUS, 0.0, LENGTH)
    for name, sc in results.items():
        fs = fit.FingerSkin(sc, "R", 1)
        rots = choreo.finger_rotations(rig, "R", {1: (a, b, c)}, thumb_y=ty)
        verts, _ = fs.skin(palm_m, [rots[p] for p in fs.paths])
        loc = fit.to_local(verts, cp, cr)
        print(f"  {name}: thumb clearance {float(sdf(loc).min()) * 1000:.1f} mm, nearest along the shaft "
              f"{float(loc[np.argmin(sdf(loc)), 2]) * 100:.1f} cm")
    print()
    print(f"CIG_GRIP = (np.array([{g1[0][0]:.5f}, {g1[0][1]:.5f}, {g1[0][2]:.5f}]), "
          f"np.array([{g1[1][0]:.5f}, {g1[1][1]:.5f}, {g1[1][2]:.5f}, {g1[1][3]:.5f}]))")
    print(f"CIG_CURLS[1] = ({a}, {b}, {c})")
    print(f"CIG_THUMB_Y = {ty:.1f}")
    print(f"anchor (preview.CIG_ANCHOR, TrueLength.GripZ) = {preview.CIG_ANCHOR + args.shift:.4f}")


if __name__ == "__main__":
    main()
