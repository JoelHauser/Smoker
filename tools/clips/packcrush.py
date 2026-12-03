"""PackCrush.cs mirrored (the empty pack crumpled in the fist, the last cigarette's start): the same field of position, so the hands are
fitted on the very shape the client draws. Pack frame (pack.py / PackShape): x across, y front 0 -> back, z along, lid end at -z.
PackCrushTests (C#) compares the two on the meshes the client dumps; change both together."""
import math

import numpy as np

ACROSS, SIDES, BOW, DEEP, SHORTER = 0.50, 0.42, 0.30, 0.30, 0.16
BEND_DEGREES, TWIST_DEGREES, LEAN, LID_PINCH = 22.0, 26.0, 0.18, 0.45
GRIP_AT, GRIP_WIDTH = 0.18, 0.95
CREASE_DEPTH, CREASES = 0.0042, 9


def _rng(seed):
    s = ((seed * 2654435761) & 0xFFFFFFFF) ^ 0x9E3779B9 | 1
    while True:
        s ^= (s << 13) & 0xFFFFFFFF
        s ^= s >> 17
        s ^= (s << 5) & 0xFFFFFFFF
        yield (s & 0xFFFFFF) / 16777216.0


def folds(seed):
    r = _rng(seed)
    out = []
    for _ in range(CREASES):
        nx = next(r) * 2 - 1
        ny = (next(r) * 2 - 1) * 0.6
        nz = next(r) * 2 - 1
        nl = math.sqrt(nx * nx + ny * ny + nz * nz) + 1e-6
        freq = 22 + 40 * next(r)
        phase = next(r)
        amp = 0.4 + 0.6 * next(r)
        out.append((nx / nl, ny / nl, nz / nl, freq, phase, amp))
    return out


def _tri(s):
    f = s - np.floor(s)
    return 4 * np.abs(f - 0.5) - 1


def _smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def crushed(P, c, box, seed):
    """Points P (n, 3) of the pack (box: x0, x1, y0, y1, z0, z1) crushed by c (0 whole, 1 in the fist)."""
    P = np.asarray(P, float)
    if c <= 0:
        return P.copy()
    c = min(c, 1.0)
    x0, x1, y0, y1, z0, z1 = box
    cx, cy, cz = (x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2
    hw, hd, hh = (x1 - x0) / 2, (y1 - y0) / 2, (z1 - z0) / 2
    u, v, w = (P[:, 0] - cx) / hw, (P[:, 1] - cy) / hd, (P[:, 2] - cz) / hh
    g = np.exp(-((w - GRIP_AT) / GRIP_WIDTH) ** 2)
    top = _smooth((-w - 0.35) / 0.65)
    k = c * c * (3 - 2 * c)
    x = u * (1 - k * (ACROSS * g + LID_PINCH * top)) - k * LEAN * g * (1 - v * v) * (u + 1) * 0.5
    x = x - np.sign(u) * k * SIDES * (1 - v * v) * u * u * (g + 0.5 * top)
    y = v * (1 - k * DEEP * (g + 0.3 * top)) + np.sign(v) * k * BOW * (1 - u * u) * v * v * g
    z = w * (1 - k * SHORTER)
    o = np.stack([cx + x * hw, cy + y * hd, cz + z * hh], 1)
    crease = np.zeros(len(P))
    for fx, fy, fz, fr, ph, am in folds(seed):
        crease += am * _tri((P[:, 0] * fx + P[:, 1] * fy + P[:, 2] * fz) * fr + ph)
    depth = k * CREASE_DEPTH * (0.45 + g + 0.6 * top) * crease / CREASES * 2.2
    o[:, 2] += 0.35 * depth * _tri(P[:, 0] * 31 + P[:, 1] * 17 + 0.3)
    rx, ry = o[:, 0] - cx, (o[:, 1] - cy) * 1.6
    rl = np.sqrt(rx * rx + ry * ry)
    ok = rl > 1e-5
    rl = np.where(ok, rl, 1.0)
    o[:, 0] += np.where(ok, -rx / rl * depth, 0)
    o[:, 1] += np.where(ok, -ry / rl * 0.7 * depth, 0)
    tw = k * math.radians(TWIST_DEGREES) * (w - GRIP_AT) * 0.5
    tx, ty = o[:, 0] - cx, o[:, 1] - cy
    o[:, 0], o[:, 1] = cx + tx * np.cos(tw) - ty * np.sin(tw), cy + tx * np.sin(tw) + ty * np.cos(tw)
    a = k * math.radians(BEND_DEGREES) * (w - GRIP_AT) * 0.5
    dz, dy = o[:, 2] - (cz + GRIP_AT * hh), o[:, 1] - cy
    return np.stack([o[:, 0], cy + dy * np.cos(a) - dz * np.sin(a), cz + GRIP_AT * hh + dy * np.sin(a) + dz * np.cos(a)], 1)


def obj_points(path):
    return np.array([[float(x) for x in l.split()[1:4]] for l in open(path) if l.startswith("v ")])


if __name__ == "__main__":
    # parity with the C#: python crushed(dump/crush_000) against dump/crush_XXX (PackDump, seed 7)
    import sys
    d = sys.argv[1]
    box = (-0.0303, 0.0303, 0.0, 0.0273, -0.0474, 0.0474)
    p0 = obj_points(f"{d}/crush_000.obj")
    for c, n in ((0.35, "035"), (0.7, "070"), (1.0, "100")):
        err = np.linalg.norm(crushed(p0, c, box, 7) - obj_points(f"{d}/crush_{n}.obj"), axis=1).max()
        print(f"c {c}: worst {err * 1000:.4f} mm")
