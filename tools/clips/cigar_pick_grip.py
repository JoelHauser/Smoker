"""The hold a cigar is taken out of its box with (cigar.py's PICKS): the hand reaches across the open box from the right, the palm level over
it, and bends at the knuckles: the thumb down the near side of the cigar, index and middle finger down the far side. (In the smoking hold the
fingers are nearly straight: at the box all the bend was in the wrist, 85 deg.)

    python tools/clips/cigar_pick_grip.py --spt H:/SPT4.1.X
"""
import argparse
from concurrent.futures import ProcessPoolExecutor

import numpy as np

import fit
import grip_fit as gf
from cigar_grip import setup
from style_classic import nrm, rodrigues

STARTS = [((58.0, 34.0, 16.0), (62.0, 34.0, 16.0), (40.0, 10.0, 5.0, -20.0)), ((48.0, 30.0, 14.0), (52.0, 30.0, 14.0), (45.0, 0.0, 0.0, -35.0)),
          ((44.0, 40.0, 20.0), (48.0, 40.0, 20.0), (60.0, 5.0, 5.0, -30.0)), ((36.0, 48.0, 28.0), (40.0, 50.0, 28.0), (50.0, 5.0, 0.0, -45.0))]        # index, middle, thumb
SL = 25.0
SHAFT = (-float(np.sin(np.radians(SL))), 0.0, float(np.cos(np.radians(SL))))       # mouth end -> foot in the palm: slantwise across the fingers, so the hand lies along the forearm
FREE = 0.055            # mouth end to the pinch
PRESS = 0.0012


def fit_one(job):
    spt, cigar, seed = job
    rig, _, hands, p = setup(spt, cigar)
    r, length, eye, g = p["Radius"], p["Length"], np.eye(4), hands.default
    rng = np.random.default_rng(seed)

    def digit(d, c, ty=0.0, glove=g):
        return hands.digit(glove, d, eye, tuple(c), ty)

    def end(m):
        return (m @ np.array([-0.016, 0, 0, 1.0]))[:3]
    index, middle, thumb = STARTS[seed]
    start = np.array([0.0] * 5 + [*thumb, *index, *middle])

    def frame(x):
        ti, tt = end(digit(2, x[9:12])[2]), end(digit(1, x[5:8], x[8])[2])
        u = nrm(ti - tt)                                    # thumb -> index
        s = nrm(np.array(SHAFT))
        s = nrm(rodrigues(rodrigues(s, u, x[3]), nrm(np.cross(s, u)), x[4]))
        c = (ti + tt) / 2 + x[:3] / 1000
        rot = gf.rot_z(s, np.cross(nrm(u - s * (u @ s)), s))        # its y: across, thumb -> index
        return c - s * FREE, rot

    def press(x, glove=g):
        o, rot = frame(x)
        out = {}
        for d, c, ty in ((1, x[5:8], x[8]), (2, x[9:12], 0.0), (3, x[12:15], 0.0)):
            v, seg, _ = digit(d, c, float(ty), glove)
            loc = fit.to_local(v, o, rot)
            pen = -fit.capsule_sd(loc, r, 0.0, length)
            j = int(np.argmax(pen))
            out[d] = (float(pen[j]), int(seg[j]), loc[j])
        return out

    def cost(x):
        out = press(x)
        c = sum((1000 * (out[d][0] - PRESS)) ** 2 for d in (1, 2)) + 0.5 * (1000 * (out[3][0] - PRESS)) ** 2
        c += (3.0 if out[1][1] != 2 else 0.0) + (3.0 if out[2][1] == 0 else 0.0)
        c += 8.0 * max(0.0, float(nrm(out[1][2][:2]) @ nrm(out[2][2][:2])) + 0.85)          # across from each other
        c += 400.0 * max(0.0, abs(float(out[1][2][2] - out[2][2][2])) - 0.012)                # and not far apart along it
        ti, tt = end(digit(2, x[9:12])[2]), end(digit(1, x[5:8], x[8])[2])
        u, mid = nrm(ti - tt), (ti + tt) / 2
        c += 30.0 * max(0.0, abs(float(u[1])) - 0.17) + 900.0 * max(0.0, float(mid[1]) + 0.078)      # level with the palm, and well below it
        d = x - start
        return c + 0.004 * float((d[:3] ** 2).sum()) + 0.004 * float((d[3:5] ** 2).sum()) + 0.0003 * float((d[5:] ** 2).sum())
    x, c = start, cost(start)
    sig = np.array([1.5, 1.5, 1.5, 3, 3, 5, 5, 5, 5, 4, 4, 4, 4, 4, 4])
    for i in range(2600):
        k = (1 - i / 2900) * (0.2 + 0.8 * rng.random())
        y = x + rng.normal(size=15) * sig * k * (rng.random(15) < 0.3)
        cy = cost(y)
        if cy < c:
            x, c = y, cy
    o, rot = frame(x)
    return cigar, c, o, rot, x, {gl[:20]: {d: round(v[0] * 1000, 1) for d, v in press(x, gl).items()} for gl in hands.scenes}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    args = ap.parse_args()
    with ProcessPoolExecutor(8) as pool:
        got = list(pool.map(fit_one, [(args.spt, c, s) for c in ("robusto", "panetela") for s in (1, 2, 3)]))
    for name in ("robusto", "panetela"):
        for g in got:
            if g[0] == name:
                print("  ", name, round(g[1], 2), g[5], np.round(g[2] * 1000).tolist(), np.round(g[4], 0).tolist())
        _, c, o, rot, x, _ = min((g for g in got if g[0] == name), key=lambda g: g[1])
        v = lambda a: ", ".join(f"{float(k):.5f}" for k in a)
        t = lambda a: "(" + ", ".join(f"{float(k):.1f}" for k in a) + ")"
        print(f'    "{name}": ((np.array([{v(o)}]), np.array([{v(rot)}])),\n        {{1: {t(x[5:8])}, 2: {t(x[9:12])}, 3: {t(x[12:15])}, '
              f"4: (66.0, 80.0, 44.0), 5: (66.0, 80.0, 44.0)}}, {x[8]:.1f}),", flush=True)


if __name__ == "__main__":
    main()
