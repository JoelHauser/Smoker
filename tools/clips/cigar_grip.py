"""The cigar hold, fitted on the glove skin: between the thumb and index pads, the middle finger under it (a cigar is
held like that, not between two fingers: it is three times as thick as a cigarette and heavier toward the foot), ring and
little fingers loosely curled. One fit per cigar, by its own radius (SmokableProfile.cs).

    python tools/clips/cigar_grip.py --spt H:/SPT4.1.X --cigar robusto

Prints the grip in the form cigar.GRIPS keeps. grip_fit.py does the index and thumb (its shaft made this cigar's).
"""
import argparse
import itertools
import os
import re
import sys
from concurrent.futures import ProcessPoolExecutor

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import UnityPy        # noqa: E402
import choreo         # noqa: E402
import cliplib        # noqa: E402
import fit            # noqa: E402
import grip_fit as gf  # noqa: E402
import preview        # noqa: E402
import rigfk          # noqa: E402
from author import BASE  # noqa: E402
from style_classic import Style  # noqa: E402

PROFILE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "src", "Smoker.Client", "Cigars", "SmokableProfile.cs")
INDEX = [(20, 42, 26), (28, 50, 30), (36, 46, 24), (38, 58, 32), (24, 60, 36), (12, 54, 34)]


def profile(cigar):
    """The cigar's numbers (m) out of SmokableProfile.cs."""
    src = open(PROFILE, encoding="utf-8").read()
    body = re.search(r'Id = "' + cigar + r'"(.*?)\};', src, re.S)[1]
    return {k: float(v) for k, v in re.findall(r"(\w+) = (-?[\d.]+)f\b", body)}


def under(rig, hands, h, grip, curls, ty, r, length):
    """Middle finger closed onto the shaft from below; ring and little kept 3 mm or more off it."""
    pp, pr = rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar)
    palm_m = preview.trs(pp, pr, np.ones(3))
    origin, rot = choreo.attach(rig, pp, pr, *grip)

    def depth(d, c):
        out = {}
        for glove in hands.scenes:
            v, _, _ = hands.digit(glove, d, palm_m, c, ty)
            out[glove] = float(-fit.capsule_sd(fit.to_local(v, origin, rot), r, 0.0, length).min())
        return out
    best = {}
    for d, want in ((3, 0.0010), (4, -0.0040), (5, -0.0060)):
        for a, b, share in itertools.product(range(10, 75, 6), range(10, 86, 8), (0.55, 0.7)):
            c = (a, b, b * share)
            p = depth(d, c) if d == 3 else {hands.default: depth_one(hands, rig, d, c, palm_m, origin, rot, ty, r, length)}
            miss = abs(p[hands.default] - want)
            if d != 3:
                miss = max(0.0, p[hands.default] - want) * 3 + 0.00004 * (abs(a - (44 if d == 4 else 50)) + abs(b - (56 if d == 4 else 58)))
            else:
                miss += 0.5 * max(0.0, max(p.values()) - 0.0032) + 0.00002 * (abs(a - 40) + abs(b - 52))
            if d not in best or miss < best[d][0]:
                best[d] = (miss, tuple(round(x, 1) for x in c), p)
    return {**curls, **{d: b[1] for d, b in best.items()}}, {d: b[2] for d, b in best.items()}


def depth_one(hands, rig, d, c, palm_m, origin, rot, ty, r, length):
    v, _, _ = hands.digit(hands.default, d, palm_m, c, ty)
    return float(-fit.capsule_sd(fit.to_local(v, origin, rot), r, 0.0, length).min())


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    ap.add_argument("--cigar", required=True)
    ap.add_argument("--workers", type=int, default=6, help="index shapes fitted at once (one process each)")
    args = ap.parse_args()
    with ProcessPoolExecutor(args.workers) as pool:
        found = [r for r in pool.map(one, [(args.spt, args.cigar, iv) for iv in INDEX]) if r is not None]
    grip, curls, ty, _, best = min(found, key=lambda r: r[4][0])
    rig, style, hands, p = setup(args.spt, args.cigar)
    curls, depths = under(rig, hands, style.relax, grip, curls, ty, p["Radius"], p["Length"])
    print("middle / ring / little into the leaf (mm):", {d: {g[:22]: round(v * 1000, 1) for g, v in x.items()} for d, x in depths.items()})
    (op, oq) = grip
    print(f"    \"{args.cigar}\": ((np.array([{', '.join(f'{x:.5f}' for x in op)}]), np.array([{', '.join(f'{x:.5f}' for x in oq)}])),\n"
          f"        {({k: tuple(float(x) for x in curls[k]) for k in sorted(curls)})}, {ty:.1f}),")


def one(job):
    """The hold with one index shape: the shaft across the fingers (the palm's z, the foot on the little finger's side, so at the lips
    the hand comes level from the right as in Joel's pinch reference), index over it, thumb pad on its other side."""
    spt, cigar, iv = job
    rig, style, hands, p = setup(spt, cigar)
    r, length, free = p["Radius"], p["Length"], p["GripZ"]
    I, g = np.eye(4), hands.default
    index = lambda glove: hands.digit(glove, 2, I, iv)
    v, seg, _ = index(g)
    loose, lseg, _ = hands.digit(g, 1, I, (0, 20, 20), -20.0)
    side = np.sign(float(loose[:, 2].mean()))                       # the thumb's side of the palm, along z
    A = np.array([0.0, 0.0, -side])                                 # mouth end -> foot
    pad = v[seg == 2]
    best = None
    for tilt in range(-60, 61, 10):                                 # the pinch line, index -> thumb, in the plane across the shaft
        tip = np.array([1.0, 0.0, 0.0]) * np.cos(np.radians(tilt)) + np.array([0.0, -1.0, 0.0]) * np.sin(np.radians(tilt))
        for n in (tip, np.array([-tip[1], tip[0], 0.0])):
            n = n / np.linalg.norm(n)
            if n @ (loose[lseg == 2].mean(0) - pad.mean(0)) < 0:
                n = -n
            C = pad[np.argmax(pad @ n)] + n * r
            rot = gf.rot_z(A, np.cross(A, n))
            for _ in range(8):
                pen = float(-fit.capsule_sd(fit.to_local(v, C - A * free, rot), r, 0.0, length).min())
                C = C + n * (pen - 0.0012)
            o, target = C - A * free, C + n * r
            grid, step = [(ty, a, b, c) for ty in range(-80, 41, 15) for a in range(-40, 61, 15) for b in range(-10, 61, 15) for c in range(-10, 56, 15)], 15
            top = None
            while step >= 3:
                for ty, a, b, c in grid:
                    tv, ts, tm = hands.digit(g, 1, I, (a, b, c), float(ty))
                    loc = fit.to_local(tv, o, rot)
                    pen = float(-fit.capsule_sd(loc, r, 0.0, length).min())
                    miss = float(np.linalg.norm((tm @ np.array([-0.02, 0, 0, 1.0]))[:3] - target))
                    sc = 300 * abs(pen - 0.0012) + 20 * miss + 0.004 * (max(0, abs(b) - 40) + max(0, c - 45)) + 0.002 * abs(b - c)
                    if top is None or sc < top[0]:
                        top = (sc, (ty, a, b, c), pen, miss)
                step //= 2
                ty, a, b, c = top[1]
                grid = [(ty + i * step, a + j * step, b + k * step, max(-10, c + m * step)) for i in (-1, 0, 1) for j in (-1, 0, 1) for k in (-1, 0, 1) for m in (-1, 0, 1)]
            if best is None or top[0] < best[0]:
                best = (top[0], o, rot, top[1], top[2], top[3], tilt, [round(1000 * float(-fit.capsule_sd(fit.to_local(index(h)[0], o, rot), r, 0, length).min()), 1) for h in hands.scenes])
    sc, o, rot, (ty, a, b, c), pen, miss, tilt, press = best
    print(f"  index {iv}: score {sc:.3f}, thumb press {pen * 1000:.1f} mm, pad {miss * 1000:.1f} mm off, pinch line {tilt}, index press per glove {press}", flush=True)
    return (o, rot), {1: (a, b, c), 2: iv}, float(ty), None, (sc,)


def setup(spt, cigar):
    p = profile(cigar)
    gf.RADIUS, gf.LENGTH, gf.FREE, gf.FAR_TOUCH, gf.PRESS = p["Radius"], p["Length"], p["GripZ"], 0.10, 0.0012
    gf.LIPS_FREE = 0.030

    rest, parent = rigfk.load_rig(spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    t = next(t for t in (o.read_typetree() for o in UnityPy.load(BASE).objects if o.type.name == "AnimationClip") if t["m_Name"] == "smoker_smoke_1")
    rig = choreo.Rig(rest, parent, rigfk.Pose(rest, parent, cliplib.channels(t, paths), cliplib.decode(t)[1].copy()), 0)
    style, hands = Style(rig), gf.Hands(spt, rig)
    return rig, style, hands, p


if __name__ == "__main__":
    main()
