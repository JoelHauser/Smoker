"""The left hand under a cigar box, fitted on the glove skin: the box lies on the open palm and fingers, the thumb up its left
side. The box's frame: x across, y up from its bottom, z front -> back (CigarBoxDesign). One fit per box.

    python tools/clips/cigar_box_grip.py --spt H:/SPT4.1.X --cigars .work/cigars

Prints the box in the palm's frame, the curls and the thumb's turn, as cigar.BOXES keeps them.
"""
import argparse
import itertools
import json
import os
import sys
import types
from concurrent.futures import ProcessPoolExecutor

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import choreo      # noqa: E402
import fit         # noqa: E402
import handset     # noqa: E402
import preview     # noqa: E402
import rigfk       # noqa: E402

PRESS = 0.0008
HAND = None


def slab_sd(p, lo, hi):
    q = np.maximum(lo - p, p - hi)
    return np.linalg.norm(np.maximum(q, 0.0), axis=1) + np.minimum(q.max(1), 0.0)


def load(spt):
    global HAND
    rest, _ = rigfk.load_rig(spt)
    rig = types.SimpleNamespace(rest=rest, find=lambda n: rigfk.find(rest, n))
    HAND = {}
    for rel in (handset.DEFAULT, handset.FIT[0], handset.THIN[0]):
        hm = handset.load(spt, [rel])[0]
        sc = types.SimpleNamespace(rig=rig, hands=hm.mesh)
        fs = {d: fit.FingerSkin(sc, "L", d) for d in range(1, 6)}
        bi = hm.mesh.bone_names.index("Base HumanLPalm")
        dom = hm.mesh.bones[np.arange(len(hm.mesh.verts)), hm.mesh.weights.argmax(1)]
        v = np.c_[hm.mesh.verts[dom == bi], np.ones((dom == bi).sum())]
        HAND[hm.name] = (rig, fs, (v @ hm.mesh.bind[bi].T)[:, :3])


def digit(glove, d, c, ty=0.0):
    rig, fs, _ = HAND[glove]
    r = choreo.finger_rotations(rig, "L", {d: c}, thumb_y=ty if d == 1 else 0.0)
    return fs[d].skin(np.eye(4), [r[p] for p in fs[d].paths])[0]


def one(job):
    spt, name, size, yaw = job
    if HAND is None:
        load(spt)
    w, h, l = size
    g = handset.DEFAULT.split("/")[0]
    _, _, palm = HAND[g]
    thumb = np.sign(digit(g, 1, (0, 10, 10))[:, 2].mean())        # which side of the palm (its z) the thumb is on
    up, fwd = np.array([0.0, -1.0, 0.0]), None
    a = np.radians(yaw)                                            # the fingers point ahead, this far to the right
    left = np.array([0.0, 0.0, thumb])
    fwd = np.array([-1.0, 0, 0]) * np.cos(a) + left * np.sin(a)
    right = np.array([-1.0, 0, 0]) * np.sin(a) - left * np.cos(a)
    M = np.stack([right, up, fwd], axis=1)
    if np.linalg.det(M) < 0:
        raise SystemExit("the box came out mirrored: the hand's axes are not as cigar_box_grip.py takes them")
    level = float((palm @ up).max())
    curls = {}
    for d in (2, 3, 4, 5):                                         # each finger bent until it meets the box's bottom
        best = min(((abs(float((digit(g, d, (a_, b, 0.6 * b)) @ up).max()) - level) + 0.00003 * abs(b - 12) + 0.00003 * abs(a_ - 2), (a_, b, round(0.6 * b, 1)))
                    for a_ in range(-10, 21, 2) for b in range(2, 31, 2)))
        curls[d] = best[1]
    lo, hi = np.array([-w / 2, 0.0, -l / 2]), np.array([w / 2, h, l / 2])
    found = None
    allv = np.vstack([palm] + [digit(g, d, curls[d]) for d in curls])
    middle = allv.mean(0)
    for side in np.arange(-0.01, 0.036, 0.005):                    # the left wall this far in from the palm's thumb edge
        edge = float((palm @ -right).max())
        for along in (-0.02, 0.0, 0.02):
            o = -right * (edge - side) + right * (w / 2) + up * (level - PRESS) + fwd * (float(middle @ fwd) + along)
            for ty, x, b, c in itertools.product(range(-60, 61, 12), range(-40, 41, 10), range(-10, 51, 12), range(-10, 51, 15)):
                v = digit(g, 1, (x, b, c), float(ty))
                q = (v - o) @ M
                sd = slab_sd(q, lo, hi)
                tip = q[sd < 0.004]
                on = float((np.abs(tip[:, 0] - lo[0]) < 0.004).mean()) if len(tip) else 0.0
                pen = float(-sd.min())
                s = 300 * abs(pen - PRESS) + 0.6 * (1 - on) + 0.002 * (max(0, abs(x) - 25) + max(0, b - 35) + max(0, c - 35)) - 6 * float(np.clip(q[:, 1].max(), 0, min(h, 0.03))) \
                    + 4 * abs(along) - 0.0008 * min(len(tip), 100)
                if found is None or s < found[0]:
                    found = (s, o, (x, b, c), ty, pen, on, len(tip))
    s, o, t, ty, pen, on, n = found
    curls[1] = t
    press = {}
    for glove in HAND:
        press[glove[:20]] = [round(-1000 * float(slab_sd((v - o) @ M, lo, hi).min()), 1) for v in
                             [digit(glove, d, curls[d], float(ty)) for d in range(1, 6)] + [HAND[glove][2]]]
    return s, name, yaw, o, choreo.q_from_m(M), {k: curls[k] for k in sorted(curls)}, ty, press, (round(on, 2), n)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    ap.add_argument("--cigars", required=True)
    args = ap.parse_args()
    boxes = json.load(open(os.path.join(args.cigars, "cigars.json"), encoding="utf-8"))["boxes"]
    jobs = [(args.spt, n, b["size"], y) for n, b in boxes.items() for y in (0, 12, 24, 36)]
    with ProcessPoolExecutor(8) as pool:
        out = list(pool.map(one, jobs))
    for n in boxes:
        for r in sorted((r for r in out if r[1] == n), key=lambda r: r[0]):
            print(f"  {n} yaw {r[2]}: score {r[0]:.3f}, thumb on the side {r[8]}, press mm (thumb..little, palm) {r[7]}")
        _, _, yaw, o, q, c, ty, _, _ = min((r for r in out if r[1] == n), key=lambda r: r[0])
        print(f"    \"{n}\": ((np.array([{', '.join(f'{x:.5f}' for x in o)}]), np.array([{', '.join(f'{x:.5f}' for x in q)}])),\n        {c}, {float(ty)}),")


if __name__ == "__main__":
    main()
