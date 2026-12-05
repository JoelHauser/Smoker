"""Refit the V cigarette grip to Joel's reference photo (2026-12-05: "the cigarette currently sits too deep between the fingers. Move it
closer to the tips of the index and middle fingers"; "the right thumb ... should rest more naturally alongside the index finger").

    python -I tools/clips/grip_ref.py --spt H:/SPT4.1.X

1. The cigarette moves from the deep V (80% of the way up the proximal phalanges, grip_deep.py) to the middle phalanges, keeping how it
   lies across the two fingers AND where along its own length they hold it (the filter / paper join: grip_v.py's slide, so the filter
   stays free for the lips).
2. Index and middle: each glove pressing the paper ~1.5 mm (the old squeeze), the bend spread over the three joints (a relaxed curve:
   no straight finger with a hooked tip), near the photo's loose curl. Ring and little: a looser cascade than the closed fist, clear of
   the shaft.
3. The thumb: its pad under the index's middle phalanx near the PIP joint, its last segment running with the index (not folded across
   the palm), resting on the glove (grip_v_thumb.Shell: default touching, thickest pressing <= 1.5 mm, thinnest never inside), clear of
   the shaft by 1 mm and nothing by the filter end; both outer joints within an easy bend.
Prints old | new numbers and the constants to paste into style_classic.py."""
import argparse
import itertools
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import choreo        # noqa: E402
import cliplib       # noqa: E402
import fit           # noqa: E402
import grip_v_thumb  # noqa: E402
import handset       # noqa: E402
import lab           # noqa: E402
import preview       # noqa: E402
import rigfk         # noqa: E402
import UnityPy       # noqa: E402
from author import BASE                                                                      # noqa: E402
from grip_deep import LENGTH, RADIUS, compose, frame, inverse, joints, nrm, press           # noqa: E402
from style_classic import CIG_CURLS, CIG_GRIP, CIG_SPREAD, CIG_THUMB_Y, Style               # noqa: E402

PRESS = 0.0015
RELAXED = {2: (18, 26, 13), 3: (20, 28, 14)}          # the photo's loose index / middle (deg: MCP, PIP, DIP)
RING_LITTLE = {4: (40, 52, 32), 5: (48, 56, 34)}      # a looser cascade (was 56/66/40, 66/70/42: the closed fist)
THUMB_EASY = (32, 28)                                  # MCP, IP: past these the thumb reads as bent


def thumb_seg_dir(rig, palm_m, ty, curls):
    """The thumb's last segment's direction (world) and its pad (world)."""
    rots = choreo.finger_rotations(rig, "R", {1: curls}, thumb_y=ty)
    m = palm_m
    pts = []
    for j in (1, 2, 3):
        p = rig.find(f"Base HumanRDigit1{j}")
        m = m @ preview.trs(rig.rest[p][0], rots[p], np.ones(3))
        pts.append(m[:3, 3].copy())
    tip = (m @ np.array([-0.02, 0, 0, 1.0]))[:3]
    return nrm(tip - pts[-1]), tip


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    a = ap.parse_args()
    rest, parent = rigfk.load_rig(a.spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    env = UnityPy.load(BASE)
    objs = {o.read_typetree()["m_Name"]: o for o in env.objects if o.type.name == "AnimationClip"}
    trees = {n: objs[n].read_typetree() for n in ("smoker_smoke_1", "smoker_start")}
    chans = {n: cliplib.channels(t, paths) for n, t in trees.items()}
    ref = rigfk.Pose(rest, parent, chans["smoker_smoke_1"], cliplib.decode(trees["smoker_smoke_1"])[1].copy())
    rig = choreo.Rig(rest, parent, ref, 0)
    style = Style(rig)
    scene = lab.Scene(a.spt, BASE, rig, chans["smoker_start"])
    g0 = (np.asarray(CIG_GRIP[0], float), np.asarray(CIG_GRIP[1], float))
    print("OLD press mm:", {d: round(v * 1000, 1) for d, v in press(scene, style, CIG_CURLS, CIG_SPREAD, g0).items()}, flush=True)

    # 1-2: the cigarette as it lies on the two fingers (deep frame), moved onto their middle phalanges
    local = compose(inverse(frame(rig, CIG_CURLS, CIG_SPREAD, "deep")), g0)
    best = None
    for ia, ib, ma, mb, si, sm in itertools.product((10, 16, 22, 28), (18, 26, 34), (12, 18, 24, 30), (20, 28, 36),
                                                     (-16, -12, -8, -4), (0, 4, 8, 12)):
        curls = {**CIG_CURLS, 2: (ia, ib, round(ib * 0.5)), 3: (ma, mb, round(mb * 0.5)), **RING_LITTLE}
        spreads = {**CIG_SPREAD, 2: si, 3: sm}
        grip = compose(frame(rig, curls, spreads, "mid"), local)
        p = press(scene, style, curls, spreads, grip, digits=(2, 3))
        natural = sum(abs(x - y) for d in (2, 3) for x, y in zip(curls[d], RELAXED[d]))
        score = abs(p[2] - PRESS) + abs(p[3] - PRESS) + 0.00003 * natural + 0.0002 * abs(ia - ma) / 10
        if best is None or score < best[0]:
            best = (score, curls, spreads, grip, p)
    _, curls, spreads, grip, _ = best
    allp = press(scene, style, curls, spreads, grip)
    print("NEW press mm:", {d: round(v * 1000, 1) for d, v in allp.items()}, "(+ = into the paper; 4, 5 should be < 0)", flush=True)
    for d in (4, 5):
        if allp[d] > -0.001:
            print(f"  WARNING digit {d} within 1 mm of the shaft", flush=True)

    # where along the fingers it now sits (0 = MCP, 1 = PIP, 2 = DIP, 3 = tip), both grips
    h = style.relax
    pp, pr = rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar)
    palm_m = preview.trs(pp, pr, np.ones(3))
    for tag, cu, sp, gr in (("OLD", CIG_CURLS, CIG_SPREAD, g0), ("NEW", curls, spreads, grip)):
        cp_, cr_ = choreo.attach(rig, pp, pr, *gr)
        axis = rigfk.qrot(cr_, np.array([0.0, 0.0, 1.0]))
        out = []
        for d in (2, 3):
            J = [pp + rigfk.qrot(pr, j) for j in joints(rig, cu, sp, d)]
            # the finger point nearest the shaft's line
            best_s, best_d = None, 1e9
            for k in range(3):
                for u in np.linspace(0, 1, 21):
                    q = J[k] + (J[k + 1] - J[k]) * u
                    w = q - cp_
                    dist = np.linalg.norm(w - axis * (w @ axis))
                    if dist < best_d:
                        best_d, best_s = dist, k + u
            out.append(round(best_s, 2))
        print(f"{tag}: the shaft crosses index / middle at {out} (0 MCP, 1 PIP, 2 DIP, 3 tip)", flush=True)

    # 3: the thumb, against the new hand
    grip_v_thumb.CIG_CURLS, grip_v_thumb.CIG_SPREAD = curls, spreads
    cp, cr = choreo.attach(rig, pp, pr, *grip)
    gloves = {"thickest": handset.FIT[0], "default": handset.DEFAULT, "thinnest": handset.THIN[0]}
    shells = {k: grip_v_thumb.Shell(rig, handset.load(a.spt, [rel])[0], palm_m) for k, rel in gloves.items()}
    cig = lambda v: fit.capsule_sd(fit.to_local(v, cp, cr), RADIUS, 0.0, LENGTH)
    pi = [pp + rigfk.qrot(pr, j) for j in joints(rig, curls, spreads, 2)]
    palmar = rigfk.qrot(pr, np.array([0.0, -1.0, 0.0]))
    # the pad under the index's proximal phalanx (35-75% of the way to the PIP: the knuckle-to-PIP span is 5.5 cm on this rig and
    # no thumb pose reaches the PIP itself, 18 mm short at best), a finger's thickness to the palm side
    # (under it, the curled middle finger is there: every thumb reaching it went 4-7 mm into the hand; so along its thumb-side flank, as
    # in the photo: radial = away from the middle finger, across the index)
    pm_ = [pp + rigfk.qrot(pr, j) for j in joints(rig, curls, spreads, 3)]
    ax_ = nrm(pi[1] - pi[0])
    radial = pi[0] - pm_[0]
    radial = nrm(radial - ax_ * (radial @ ax_))
    seg_a = pi[0] + (pi[1] - pi[0]) * 0.30 + radial * 0.012 + palmar * 0.004
    seg_b = pi[0] + (pi[1] - pi[0]) * 0.75 + radial * 0.012 + palmar * 0.004
    index_dir = nrm(pi[1] - pi[0])
    print("thumb: searching", flush=True)
    cands = []
    for ty, c1, c2, c3 in itertools.product(range(-90, 81, 5), range(-10, 61, 5), range(0, 41, 5), range(0, 36, 5)):
        gaps, worst_cig, by_filter = {}, 1.0, 0.0
        for k, sh in shells.items():
            v, seg = sh.thumb_pts(palm_m, ty, (c1, c2, c3))
            gaps[k] = sh.quick(v[seg >= 1])
            worst_cig = min(worst_cig, float(cig(v).min()))
            loc = fit.to_local(v, cp, cr)
            by_filter = max(by_filter, float(np.max(np.where((np.hypot(loc[:, 0], loc[:, 1]) < 0.015) & (loc[:, 2] < 0.008), 0.008 - loc[:, 2], 0.0))))
        d_, pad = thumb_seg_dir(rig, palm_m, ty, (c1, c2, c3))
        along = float(np.degrees(np.arccos(np.clip(d_ @ index_dir, -1, 1))))
        u_ = float(np.clip((pad - seg_a) @ (seg_b - seg_a) / ((seg_b - seg_a) @ (seg_b - seg_a)), 0, 1))
        miss = float(np.linalg.norm(pad - (seg_a + (seg_b - seg_a) * u_)))
        score = (500 * max(0.0, 0.0005 - gaps["default"]) + 500 * max(0.0, -0.0015 - gaps["thickest"]) + 500 * max(0.0, 0.0002 - gaps["thinnest"])
                 + 20 * max(0.0, gaps["default"] - 0.003)
                 + 400 * max(0.0, 0.001 - worst_cig) + 50 * by_filter + miss
                 + 0.0008 * max(0, c2 - THUMB_EASY[0]) + 0.0008 * max(0, c3 - THUMB_EASY[1]) + 0.0001 * abs(c2 - c3)
                 + 0.0002 * max(0.0, along - 25.0))
        rest_ = (400 * max(0.0, 0.001 - worst_cig) + 50 * by_filter + miss
                 + 0.0008 * max(0, c2 - THUMB_EASY[0]) + 0.0008 * max(0, c3 - THUMB_EASY[1]) + 0.0001 * abs(c2 - c3)
                 + 0.0002 * max(0.0, along - 25.0))
        cands.append((score, ty, (c1, c2, c3), gaps, worst_cig, miss, along, rest_))
    # the quick test calls poses 5 mm inside that the exact one finds clear (2026-12-05): the poses nearest the index re-scored on the
    # exact depth (default <= 0.3 mm, thickest <= 1.5 mm: a padded glove gives, thinnest <= 0.2 mm), the quick gaps only kept the old way
    pool = sorted(cands, key=lambda x: x[5])[:400]
    print(f"exact test on the {len(pool)} poses nearest the index", flush=True)
    rescored = []
    for c_ in pool:
        ex = {}
        for k, sh in shells.items():
            v, seg = sh.thumb_pts(palm_m, c_[1], c_[2])
            ex[k] = sh.exact(v[seg >= 1])
        sc_ = c_[7] + 500 * max(0.0, ex["default"] - 0.0003) + 500 * max(0.0, ex["thickest"] - 0.0015) + 500 * max(0.0, ex["thinnest"] - 0.0002)
        rescored.append((sc_,) + c_[1:7] + (ex,))
    rescored.sort(key=lambda x: x[0])
    print("best on the exact test:", flush=True)
    for r in rescored[:6]:
        print(f"  score {r[0]:.4f} thumb_y {r[1]} curls {r[2]}: pad {r[5] * 1000:.1f} mm off the index's flank; inside " +
              ", ".join(f"{k} {v * 1000:.1f}" for k, v in r[7].items()) + f" mm; cigarette {r[4] * 1000:+.1f} mm; along {r[6]:.0f} deg", flush=True)
    cands.sort(key=lambda x: x[0])
    for s, ty, cu, gaps, wc, miss, along, _r in cands[:5]:
        print(f"  score {s:.4f} thumb_y {ty} curls {cu}: hand gap " + ", ".join(f"{k} {g * 1000:+.1f}" for k, g in gaps.items()) +
              f" mm; cigarette {wc * 1000:+.1f} mm; pad {miss * 1000:.1f} mm from the index's underside; last segment {along:.0f} deg off the index", flush=True)
    print("nearest the index's underside, whatever the score:", flush=True)
    for s_, ty_, cu_, gaps_, wc_, miss_, along_ in sorted(cands, key=lambda x: x[5])[:8]:
        ex = {k: sh.exact(sh.thumb_pts(palm_m, ty_, cu_)[0][sh.thumb_pts(palm_m, ty_, cu_)[1] >= 1]) for k, sh in shells.items()}
        print(f"  thumb_y {ty_} curls {cu_}: pad {miss_ * 1000:.1f} mm off; quick gaps " + ", ".join(f"{k} {g * 1000:+.1f}" for k, g in gaps_.items()) +
              "; exact inside " + ", ".join(f"{k} {v * 1000:.1f}" for k, v in ex.items()) + f" mm; cigarette {wc_ * 1000:+.1f} mm; along {along_:.0f}", flush=True)
    _, ty, tc, *_ = rescored[0] if rescored[0][0] < cands[0][0] else cands[0]
    for k, sh in shells.items():
        v, seg = sh.thumb_pts(palm_m, ty, tc)
        print(f"  {k}: thumb in the hand {sh.exact(v[seg >= 1]) * 1000:.1f} mm (exact)", flush=True)
    curls = {**curls, 1: tc}
    print()
    print(f"CIG_GRIP = (np.array([{grip[0][0]:.5f}, {grip[0][1]:.5f}, {grip[0][2]:.5f}]), "
          f"np.array([{grip[1][0]:.5f}, {grip[1][1]:.5f}, {grip[1][2]:.5f}, {grip[1][3]:.5f}]))")
    print(f"CIG_CURLS = {curls}")
    print(f"CIG_SPREAD = {spreads}")
    print(f"CIG_THUMB_Y = {float(ty):.1f}")


if __name__ == "__main__":
    main()
