"""Fit the deeper V cigarette grip (Joel, 2026-11-25: "deeper V, closed hand"): the cigarette between the index and
middle fingers near their second knuckles (the proximal phalanges, just short of the PIP joints) instead of the middle
phalanges at the open fingertips; index and middle gently bent, ring and little curled in a cascade, the thumb's pad
resting on the palm side of the middle finger. Prints CIG_GRIP / CIG_CURLS / CIG_SPREAD to paste into style_classic.py.

    python -I tools/clips/grip_deep.py --spt H:/SPT4.1.X

The cigarette keeps the way it sits across the two fingers (its pose in a frame built on the two fingers at the grip
point), moved from the middle phalanges to near the PIP joints; index/middle curls and spreads are searched so each
finger's glove presses the paper ~1.5 mm (the old grip's squeeze), checked on the skinned glove (fit.FingerSkin)."""
import argparse
import itertools
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import choreo        # noqa: E402
import cliplib       # noqa: E402
import fit           # noqa: E402
import lab           # noqa: E402
import preview       # noqa: E402
import rigfk         # noqa: E402
import UnityPy       # noqa: E402
from author import BASE                                                         # noqa: E402
from style_classic import CIG_CURLS, CIG_GRIP, CIG_SPREAD, Style                # noqa: E402

RADIUS, LENGTH = 0.0039, 0.0841
PRESS = 0.0015


def nrm(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def joints(rig, curls, spreads, digit):
    """MCP, PIP, DIP, tip of a right finger in the palm's frame."""
    rots = choreo.finger_rotations(rig, "R", {digit: curls[digit]}, {digit: spreads.get(digit, 0.0)})
    T, R = np.zeros(3), np.array([0.0, 0.0, 0.0, 1.0])
    pts = []
    last = None
    for j in (1, 2, 3):
        p = rig.find(f"Base HumanRDigit{digit}{j}")
        T = T + rigfk.qrot(R, rig.rest[p][0])
        R = rigfk.qmul(R, rots[p])
        pts.append(T)
        last = rig.rest[p][0]
    pts.append(T + rigfk.qrot(R, last))
    return pts


def frame(rig, curls, spreads, where):
    """A frame on the index and middle fingers at `where` (deep: 80% of the way MCP -> PIP; old: mid middle phalanx)."""
    pi, pm = joints(rig, curls, spreads, 2), joints(rig, curls, spreads, 3)
    if where == "deep":
        a, b = pi[0] + (pi[1] - pi[0]) * 0.8, pm[0] + (pm[1] - pm[0]) * 0.8
        along = nrm((pi[1] - pi[0]) + (pm[1] - pm[0]))
    else:
        a, b = (pi[1] + pi[2]) / 2, (pm[1] + pm[2]) / 2
        along = nrm((pi[2] - pi[1]) + (pm[2] - pm[1]))
    x = nrm(b - a)
    z = nrm(np.cross(x, along))
    y = np.cross(z, x)
    return (a + b) / 2, rigfk.qnorm(choreo.q_from_matrix(np.stack([x, y, z], axis=1))) if hasattr(choreo, "q_from_matrix") \
        else _q_of(np.stack([x, y, z], axis=1))


def _q_of(M):
    t = np.trace(M)
    if t > 0:
        s = np.sqrt(t + 1.0) * 2
        return np.array([(M[2, 1] - M[1, 2]) / s, (M[0, 2] - M[2, 0]) / s, (M[1, 0] - M[0, 1]) / s, 0.25 * s])
    i = int(np.argmax(np.diag(M)))
    j, k = (i + 1) % 3, (i + 2) % 3
    s = np.sqrt(1.0 + M[i, i] - M[j, j] - M[k, k]) * 2
    q = np.zeros(4)
    q[i] = 0.25 * s
    q[j] = (M[j, i] + M[i, j]) / s
    q[k] = (M[k, i] + M[i, k]) / s
    q[3] = (M[k, j] - M[j, k]) / s
    return q


def compose(a, b):
    return a[0] + rigfk.qrot(a[1], b[0]), rigfk.qmul(a[1], b[1])


def inverse(a):
    qi = choreo.qinv(a[1])
    return -rigfk.qrot(qi, a[0]), qi


def press(scene, style, curls, spreads, grip, digits=(2, 3, 4, 5)):
    """Deepest glove penetration (m, + = into the paper) of each finger into the cigarette at `grip` (palm frame)."""
    rig = scene.rig
    h = style.relax
    pp, pr = rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar)
    palm_m = preview.trs(pp, pr, np.ones(3))
    cp, cr = choreo.attach(rig, pp, pr, *grip)
    sdf = lambda local: fit.capsule_sd(local, RADIUS, 0.0, LENGTH)
    out = {}
    for d in digits:
        fs = fit.FingerSkin(scene, "R", d)
        rots = choreo.finger_rotations(rig, "R", {d: curls[d]}, {d: spreads.get(d, 0.0)})
        verts, _ = fs.skin(palm_m, [rots[p] for p in fs.paths])
        out[d] = float(-sdf(fit.to_local(verts, cp, cr)).min())
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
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
    grip0 = (np.asarray(CIG_GRIP[0], float), np.asarray(CIG_GRIP[1], float))

    print("old grip press mm:", {d: round(v * 1000, 1) for d, v in press(scene, style, CIG_CURLS, CIG_SPREAD, grip0).items()})
    local = compose(inverse(frame(rig, CIG_CURLS, CIG_SPREAD, "old")), grip0)

    best = None
    ring_little = {4: (56, 66, 40), 5: (66, 70, 42)}
    for ia, ib, ma, mb, si, sm in itertools.product((20, 26, 32, 38), (22, 30, 38), (22, 28, 34, 40), (24, 32, 40),
                                                     (-14, -10, -6, -2), (0, 4, 8)):
        curls = {**CIG_CURLS, 2: (ia, ib, round(ib * 0.5)), 3: (ma, mb, round(mb * 0.5)), **ring_little}
        spreads = {**CIG_SPREAD, 2: si, 3: sm}
        grip = compose(frame(rig, curls, spreads, "deep"), local)
        p = press(scene, style, curls, spreads, grip, digits=(2, 3))
        score = abs(p[2] - PRESS) + abs(p[3] - PRESS) + 0.0004 * (abs(ia - ma) + abs(ib - mb)) / 10
        if best is None or score < best[0]:
            best = (score, curls, spreads, grip, p)
    _, curls, spreads, grip, p = best
    allp = press(scene, style, curls, spreads, grip)
    print("new grip press mm:", {d: round(v * 1000, 1) for d, v in allp.items()})

    # the thumb's pad on the palm side of the middle finger's proximal phalanx, out of the cigarette
    pm = joints(rig, curls, spreads, 3)
    palmar = np.array([0.0, -1.0, 0.0])                     # the rig's palm frame: palmar -Y
    target_palm = pm[0] + (pm[1] - pm[0]) * 0.55 + palmar * 0.011
    h = style.relax
    pp, pr = rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar)
    cp, cr = choreo.attach(rig, pp, pr, *grip)
    target_cig = fit.to_local((pp + rigfk.qrot(pr, target_palm))[None], cp, cr)[0]
    tb = fit.fit_thumb(scene, "R", preview.trs(pp, pr, np.ones(3)), cp, cr,
                       lambda local: fit.capsule_sd(local, RADIUS, 0.0, LENGTH), target_cig)
    ty, a, b, c = tb[1]
    curls = {**curls, 1: (round(a), round(b), round(c))}
    print(f"thumb: pad {tb[3] * 1000:.1f} mm from the middle finger target, {tb[2] * 1000:.1f} mm into the cigarette; thumb_y {ty:.0f}")
    print()
    print(f"CIG_GRIP = (np.array([{grip[0][0]:.5f}, {grip[0][1]:.5f}, {grip[0][2]:.5f}]), "
          f"np.array([{grip[1][0]:.5f}, {grip[1][1]:.5f}, {grip[1][2]:.5f}, {grip[1][3]:.5f}]))")
    print(f"CIG_CURLS = {curls}")
    print(f"CIG_SPREAD = {spreads}")
    print(f"CIG_THUMB_Y = {ty:.0f}")


if __name__ == "__main__":
    main()
