"""Whole-hand grips for the pack (pack.py), solved on the glove skin: the palm's place and turn and the fingers' joints together,
so that named finger pads lie on named spots, nothing goes into anything, and the arm is comfortable.

Fast skin: each finger segment's glove vertices carried rigidly by their bone (the fits), on the default glove (pads) and all
the probe's gloves (clearance). Results are checked afterwards on the real skinning (grasp.Probe)."""
import numpy as np
from scipy.optimize import least_squares
from scipy.spatial import cKDTree
from scipy.spatial.transform import Rotation

import choreo
import preview
import rigfk

NAMES = {1: "thumb", 2: "index", 3: "middle", 4: "ring", 5: "little"}
LO = {1: (-62, -15, -10), 2: (-12, 0, 0), 3: (-12, 0, 0), 4: (-12, 0, 0), 5: (-12, 0, 0)}
HI = {1: (55, 55, 60), 2: (85, 95, 65), 3: (85, 95, 65), 4: (88, 95, 65), 5: (90, 95, 65)}


class Skin:
    def __init__(self, style, side, per=70):
        self.s, self.rig, self.side = style, style.rig, side
        h = style.relax if side == "R" else style.rest_l
        pr = choreo.palm_rotation(self.rig, h.fingers, h.palmar)
        M, p0 = preview.q2m(pr), self.rig.to_root(h.pos)
        B = self.bones(h.curls, h.spreads, h.thumb_y)
        self.seg = {}
        rng = np.random.default_rng(1)
        for k, V in enumerate(style.probe.verts({side: h})):
            P = (V - p0) @ M
            lab = np.asarray(style.probe.hands[k].labels)
            for key in B:
                m = np.nonzero(lab == side + key)[0]
                cap = per * 6 if key == "palm" else per * 3 if key.startswith("thumb") else per
                if len(m) > cap:
                    m = rng.choice(m, cap, replace=False)
                T, R = B[key]
                self.seg.setdefault(key, {})[k] = (P[m] - T) @ R
        self.ref = style.probe.ref

    def bones(self, curls, spreads, ty):
        rots = choreo.finger_rotations(self.rig, self.side, curls, spreads or {}, ty)
        out = {"palm": (np.zeros(3), np.eye(3))}
        for d in NAMES:
            T, q = np.zeros(3), np.array([0.0, 0.0, 0.0, 1.0])
            for j in (1, 2, 3):
                p = self.rig.find(f"Base Human{self.side}Digit{d}{j}")
                T = T + rigfk.qrot(q, self.rig.rest[p][0])
                q = rigfk.qmul(q, rots[p])
                out[f"{NAMES[d]}{j}"] = (T, preview.q2m(q))
        return out

    def at(self, curls, spreads, ty, pos, R):
        """{segment: (default glove's points, every glove's points)} with the palm at (pos, R)."""
        out = {}
        for key, (T, B) in self.bones(curls, spreads, ty).items():
            tf = lambda v: ((v @ B.T + T) @ R.T) + pos
            ks = self.seg[key]
            out[key] = (tf(ks[self.ref]), tf(np.concatenate([v for v in ks.values()])))
        return out


def prism(part):
    """A convex part's signed distance (exact inside and by the faces, a lower bound by the edges)."""
    v, t = part
    n = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    n = n / np.linalg.norm(n, axis=1)[:, None]
    d = np.sum(n * v[t[:, 0]], axis=1)
    return lambda P: (P @ n.T - d).max(1)


def capsule(a, b, r):
    a, b = np.asarray(a, float), np.asarray(b, float)
    ab = b - a

    def f(P):
        u = np.clip((P - a) @ ab / (ab @ ab), 0.0, 1.0)
        return np.linalg.norm(P - a - u[:, None] * ab, axis=1) - r
    return f


def points(P, gap=0.0):
    tree = cKDTree(P)
    return lambda Q: tree.query(Q)[0] - gap


def pack_rows(curls, ty, free):
    x = []
    for d in free:
        x += list(curls[d])
    return np.array(x + [ty], float)


def solve(skin, pos, R, curls, spreads, ty, free, pads, clear, hint=None, aim=(), arm=None, tether=0.02, near=None, move=1.0, iters=60,
          all_gloves=0.0025, rolls=((0, 0, 0),), attract=(), pad_w=1.0, along=(), pad_all=False):
    """pads: [(digit, spot, outward normal, sdf, press)]: that finger's tip pad touches the surface at the spot (m, within mm).
    clear: [(sdf, skip segments)]. near: a previous result to stay close to. arm(pos, R) -> comfort residuals.
    Solves in the pack's frame. Returns dict(pos, R, curls, spreads, ty, cost, pads)."""
    lo = np.concatenate([LO[d] for d in free] + [[-30.0]])
    hi = np.concatenate([HI[d] for d in free] + [[50.0]])
    c0 = np.clip(pack_rows(curls, ty, free), lo + 0.5, hi - 0.5)

    def unpack(x, P0, R0):
        p = P0 + x[:3] * 0.01
        Rm = Rotation.from_rotvec(x[3:6] * 0.3).as_matrix() @ R0
        cu = dict(curls)
        for i, d in enumerate(free):
            cu[d] = tuple(x[6 + 3 * i:9 + 3 * i] * 30.0)
        return p, Rm, cu, float(x[-1] * 30.0)

    def residuals(x, P0, R0):
        p, Rm, cu, t = unpack(x, P0, R0)
        segs = skin.at(cu, spreads, t, p, Rm)
        out = []
        for d, spot, n, sdf, press in pads:
            q = segs[NAMES[d] + "3"][0]
            g = sdf(q)
            w = np.exp(-(g - g.min()) / 0.001)
            c = (q * w[:, None]).sum(0) / w.sum()
            off = c - spot
            out += [(g.min() + press) * 1500.0]
            out += list(off * 170.0 * (pad_w if d == 1 or pad_all else 1.0))
            # the pad side meets it, not the nail: the finger's palmar direction against the normal
            B = skin.bones(cu, spreads, t)[NAMES[d] + "3"][1]
            palmar = Rm @ B @ PALMAR(d)
            out += [1.6 * max(0.0, 0.45 - float(-palmar @ n))]
        for sdf, skip in clear:
            for key, (q, qa) in segs.items():
                if key in skip:
                    continue
                g, ga = sdf(q).min(), sdf(qa).min()
                out += [max(0.0, -g - 0.0006) * 900.0, max(0.0, -ga - all_gloves) * 900.0]
        for key, sdf in attract:
            out += [float(np.mean(np.sort(sdf(segs[key][0]))[:max(1, len(segs[key][0]) // 4)])) * 350.0]
        if along:
            BB = skin.bones(cu, spreads, t)
            for a, b, want, w in along:
                v = Rm @ (BB[b][0] - BB[a][0])
                out += list((v / np.linalg.norm(v) - want) * w)
        if arm is not None:
            out += list(arm(p, Rm))
        out += list((x[6:] - c0 / 30.0) * 0.12)
        if near is not None:
            out += list((p - near["pos"]) * 12.0)
            out += list(Rotation.from_matrix(Rm @ near["R"].T).as_rotvec() * 0.5)
        return np.array(out)
    best = None
    for rv in rolls:
        R0 = Rotation.from_euler("xyz", rv, degrees=True).as_matrix() @ R
        x0 = np.concatenate([np.zeros(6), c0 / 30.0])
        lb = np.concatenate([np.full(6, -6.0 * move), lo / 30.0])
        ub = np.concatenate([np.full(6, 6.0 * move), hi / 30.0])
        r = least_squares(residuals, x0, bounds=(lb, ub), args=(pos, R0), max_nfev=iters, diff_step=2e-3, x_scale=0.5)
        if best is None or r.cost < best[0]:
            best = (r.cost,) + unpack(r.x, pos, R0)
    cost, p, Rm, cu, t = best
    segs = skin.at(cu, spreads, t, p, Rm)
    rep = {d: (round(float(sdf(segs[NAMES[d] + "3"][0]).min()) * 1000, 1),
               round(float(np.linalg.norm(segs[NAMES[d] + "3"][0] - spot, axis=1).min()) * 1000, 1)) for d, spot, n, sdf, press in pads}
    deep = min([(round(float(sdf(q[0]).min()) * 1000, 1), key) for sdf, skip in clear for key, q in segs.items() if key not in skip], default=(9, ""))
    return dict(pos=p, R=Rm, curls=cu, spreads=spreads, ty=t, cost=float(cost), pads=rep, deepest=deep)


def PALMAR(d):
    """A finger's palm-facing direction in its last bone's frame (the palm's -y for the fingers; the thumb's pad, measured)."""
    return np.array([0.0, -1.0, 0.0])
