"""Fit finger curls to a prop using the skinned glove mesh itself (only the finger's own vertices are re-skinned
per candidate, so a grid search is cheap). Props are boxes (lighter) or capsules (cigarette) in their own frames."""
import itertools

import numpy as np

import choreo
import preview


def box_sd(local, lo, hi):
    c, e = (lo + hi) / 2, (hi - lo) / 2
    q = np.abs(local - c) - e
    return np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(axis=1), 0)


def capsule_sd(local, radius, z0, z1):
    z = np.clip(local[:, 2], z0, z1)
    return np.hypot(local[:, 0], local[:, 1]) * (local[:, 2] == z) + \
        np.linalg.norm(local - np.c_[np.zeros_like(z), np.zeros_like(z), z], axis=1) * (local[:, 2] != z) - radius


class FingerSkin:
    """Vertices dominated by one finger's bones, skinned with that finger chain only."""

    def __init__(self, scene, side, digit):
        rig, hands = scene.rig, scene.hands
        self.rig, self.side, self.digit = rig, side, digit
        self.paths = [rig.find(f"Base Human{side}Digit{digit}{j}") for j in (1, 2, 3)]
        names = [p.split("/")[-1] for p in self.paths]
        palm_name = f"Base Human{side}Palm"
        bi = {n: hands.bone_names.index(n) for n in names + [palm_name] if n in hands.bone_names}
        self.bone_idx = bi
        dom = np.array(hands.bone_names)[hands.bones[np.arange(len(hands.verts)), np.argmax(hands.weights, axis=1)]]
        self.mask = np.isin(dom, names)
        self.v = np.c_[hands.verts[self.mask], np.ones(self.mask.sum())]
        self.w = hands.weights[self.mask]
        self.b = hands.bones[self.mask]
        self.bind = hands.bind
        self.segment = np.array([names.index(n) if n in names else -1 for n in dom[self.mask]])
        self.palm_name = palm_name

    def skin(self, palm_m, rotations):
        """palm_m: 4x4 palm world; rotations: local quats for joints 1..3 -> (verts, segment index)."""
        mats = {self.palm_name: palm_m}
        parent = palm_m
        for p, q in zip(self.paths, rotations):
            m = parent @ preview.trs(self.rig.rest[p][0], q, np.ones(3))
            mats[p.split("/")[-1]] = m
            parent = m
        out = np.zeros((len(self.v), 3))
        for k in range(self.w.shape[1]):
            idx = self.b[:, k]
            ms = np.empty((len(idx), 4, 4))
            for name, bi in self.bone_idx.items():
                sel = idx == bi
                if sel.any():
                    ms[sel] = mats[name] @ self.bind[bi]
            other = ~np.isin(idx, list(self.bone_idx.values()))
            if other.any():
                ms[other] = palm_m @ self.bind[self.bone_idx[self.palm_name]]
            out += self.w[:, k:k + 1] * np.einsum("nij,nj->ni", ms, self.v)[:, :3]
        return out, self.segment


def to_local(points, T, R):
    return (points - T) @ preview.q2m(R)


def fit_wrap(scene, side, digit, palm_m, prop_T, prop_R, sdf, spread=0.0,
             mcp=range(0, 96, 3), pip=range(0, 101, 4), dip_ratio=0.65, squeeze=0.0008):
    """Curl a finger around a prop: no penetration deeper than `squeeze`, middle and tip segments touching."""
    fs = FingerSkin(scene, side, digit)
    best = None
    for a, b in itertools.product(mcp, pip):
        rots = choreo.finger_rotations(scene.rig, side, {digit: (a, b, b * dip_ratio)}, {digit: spread})
        verts, seg = fs.skin(palm_m, [rots[p] for p in fs.paths])
        sd = sdf(to_local(verts, prop_T, prop_R))
        pen = max(0.0, -sd.min() - squeeze)
        touch = [abs(sd[seg == s].min()) if (seg == s).any() else 0 for s in (1, 2)]
        score = pen * 200 + touch[0] + touch[1] + 0.002 * (a + b) / 100
        if best is None or score < best[0]:
            best = (score, (a, b, round(b * dip_ratio, 1)), -sd.min(), touch)
    return best


def fit_thumb(scene, side, palm_m, prop_T, prop_R, sdf, target_local, squeeze=0.0008):
    """Thumb: pad (2 cm past the last joint) onto target_local (prop frame) without entering the prop."""
    fs = FingerSkin(scene, side, 1)
    best = None

    def grid(center, step, span):
        if center is None:
            return itertools.product(range(-60, 61, 10), range(-30, 71, 10), range(-20, 71, 10), range(-20, 71, 10))
        return itertools.product(*[np.arange(c - span, c + span + 0.1, step) for c in center])

    candidates = list(grid(None, 0, 0))
    for stage in range(3):
        for ty, a, b, c in candidates:
            best = _thumb_try(scene, side, fs, palm_m, prop_T, prop_R, sdf, target_local, squeeze, ty, a, b, c, best)
        candidates = list(grid(best[1], (4, 2, 1)[stage], (8, 4, 2)[stage]))
    return best


def _thumb_try(scene, side, fs, palm_m, prop_T, prop_R, sdf, target_local, squeeze, ty, a, b, c, best):
    if True:
        rots = choreo.finger_rotations(scene.rig, side, {1: (a, b, c)}, thumb_y=ty)
        q = [rots[p] for p in fs.paths]
        verts, seg = fs.skin(palm_m, q)
        sd = sdf(to_local(verts, prop_T, prop_R))
        pen = max(0.0, -sd.min() - squeeze)
        # pad position
        m = palm_m
        for p, qq in zip(fs.paths, q):
            m = m @ preview.trs(scene.rig.rest[p][0], qq, np.ones(3))
        pad = (m @ np.array([-0.02, 0, 0, 1.0]))[:3]
        miss = np.linalg.norm(to_local(pad[None], prop_T, prop_R)[0] - target_local)
        score = pen * 200 + miss
        if best is None or score < best[0]:
            best = (score, (float(ty), float(a), float(b), float(c)), -sd.min(), miss)
    return best
