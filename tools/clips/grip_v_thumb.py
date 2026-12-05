"""Refit the V grip's thumb clear of its own hand (Joel 2026-12-04, screenshot: "thumb clipping into hand"). grip_v.py fitted it against the
cigarette only; self_check.py on build 12 found Rthumb2 6.0 mm inside the palm through the whole held smoke, default and thickest glove.

    python -I tools/clips/grip_v_thumb.py --spt H:/SPT4.1.X [--clear 0.0015]

The hand is the V as held (style.relax, CIG_GRIP, CIG_CURLS / CIG_SPREAD for index..little). Per glove (thickest, default, thinnest) the
"shell" is that hand's surface without the thumb: the four fingers posed, the palm. A thumb candidate (thumb_y, curls) is scored on
  - the deepest thumb vertex (outer two segments) inside the shell, on every glove: must be at most -clear (a gap);
  - the cigarette: clear of the shaft by 1 mm and nothing by the filter end (as grip_v.py);
  - its pad near where it was (the look kept), joints moderate.
Searched with a signed distance from the shell's nearest vertex normal (fast), the best few confirmed with the winding number on the
whole shell. Prints the old and new numbers and CIG_THUMB_Y / CIG_CURLS[1] to paste."""
import argparse
import itertools
import os
import sys
import types

import numpy as np
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(__file__))
import choreo        # noqa: E402
import cliplib       # noqa: E402
import contact       # noqa: E402
import fit           # noqa: E402
import handset       # noqa: E402
import lab           # noqa: E402
import preview       # noqa: E402
import rigfk         # noqa: E402
import UnityPy       # noqa: E402
from author import BASE                                                                      # noqa: E402
from grip_deep import LENGTH, RADIUS                                                         # noqa: E402
from style_classic import CIG_CURLS, CIG_GRIP, CIG_SPREAD, CIG_THUMB_Y, Style               # noqa: E402


class Shell:
    """One glove's right hand without its thumb, posed in the V; signed distance to it."""

    def __init__(self, rig, hm, palm_m):
        mesh = hm.mesh
        sc = types.SimpleNamespace(rig=rig, hands=mesh)
        labels = np.asarray(hm.labels).astype(str)
        V = np.full((len(mesh.verts), 3), np.nan)
        rots = choreo.finger_rotations(rig, "R", {d: CIG_CURLS[d] for d in (2, 3, 4, 5)}, CIG_SPREAD)
        for d in (2, 3, 4, 5):
            fs = fit.FingerSkin(sc, "R", d)
            v, _ = fs.skin(palm_m, [rots[p] for p in fs.paths])
            V[fs.mask] = v
        pi = mesh.bone_names.index("Base HumanRPalm")
        pm = labels == "Rpalm"
        hv = np.c_[mesh.verts[pm], np.ones(pm.sum())]
        V[pm] = (hv @ (palm_m @ mesh.bind[pi]).T)[:, :3]
        known = ~np.isnan(V[:, 0])
        tris = mesh.tris[known[mesh.tris].all(1)]
        self.V, self.tris = V, tris
        used = np.unique(tris)
        self.idx = used
        n = np.zeros_like(V)
        a, b, c = V[tris[:, 0]], V[tris[:, 1]], V[tris[:, 2]]
        fn = np.cross(b - a, c - a)
        for k in range(3):
            np.add.at(n, tris[:, k], fn)
        n = n[used]
        self.n = n / np.maximum(1e-12, np.linalg.norm(n, axis=1))[:, None]
        self.tree = cKDTree(V[used])
        self.thumb = fit.FingerSkin(sc, "R", 1)

    def quick(self, pts):
        """Signed: min over pts of the offset along the nearest shell vertex's normal (negative: inside)."""
        d, j = self.tree.query(pts)
        s = np.einsum("ij,ij->i", pts - self.V[self.idx][j], self.n[j])
        s = np.where(d > 0.006, d, np.minimum(d, np.abs(s)) * np.sign(s))
        return float(s.min())

    def exact(self, pts):
        """(deepest inside, m, >0) by the winding number over the whole shell; 0 if none inside."""
        d, _ = self.tree.query(pts)
        cand = pts[d < 0.008]
        if not len(cand):
            return 0.0
        w = np.concatenate([contact.winding(cand[i:i + 32], self.V, self.tris) for i in range(0, len(cand), 32)])
        ins = cand[w > 0.6]
        if not len(ins):
            return 0.0
        A, B, C = self.V[self.tris[:, 0]], self.V[self.tris[:, 1]], self.V[self.tris[:, 2]]
        return float(contact.point_tri_distance(ins, A, B, C).max())

    def thumb_pts(self, palm_m, ty, curls):
        rots = choreo.finger_rotations(self.thumb.rig, "R", {1: curls}, thumb_y=ty)
        v, seg = self.thumb.skin(palm_m, [rots[p] for p in self.thumb.paths])
        return v, seg


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    ap.add_argument("--clear", type=float, default=0.0015)
    a = ap.parse_args()
    rest, parent = rigfk.load_rig(a.spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    env = UnityPy.load(BASE)
    objs = {o.read_typetree()["m_Name"]: o for o in env.objects if o.type.name == "AnimationClip"}
    t = objs["smoker_smoke_1"].read_typetree()
    ref = rigfk.Pose(rest, parent, cliplib.channels(t, paths), cliplib.decode(t)[1].copy())
    rig = choreo.Rig(rest, parent, ref, 0)
    style = Style(rig)
    h = style.relax
    pp, pr = rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar)
    palm_m = preview.trs(pp, pr, np.ones(3))
    g = (np.asarray(CIG_GRIP[0], float), np.asarray(CIG_GRIP[1], float))
    cp, cr = choreo.attach(rig, pp, pr, *g)
    gloves = {"thickest": handset.FIT[0], "default": handset.DEFAULT, "thinnest": handset.THIN[0]}
    shells = {k: Shell(rig, handset.load(a.spt, [rel])[0], palm_m) for k, rel in gloves.items()}
    print("shells ready", flush=True)
    cig = lambda v: fit.capsule_sd(fit.to_local(v, cp, cr), RADIUS, 0.0, LENGTH)

    def report(tag, ty, curls):
        parts = []
        for k, sh in shells.items():
            v, seg = sh.thumb_pts(palm_m, ty, curls)
            outer = v[seg >= 1]
            loc = fit.to_local(v, cp, cr)
            parts.append(f"{k}: in hand {sh.exact(outer) * 1000:.1f} mm (quick {-sh.quick(outer) * 1000:+.1f}), "
                         f"cigarette {float(cig(v).min()) * 1000:+.1f} mm")
        print(f"{tag} thumb_y {ty}, curls {tuple(curls)}: " + "; ".join(parts), flush=True)

    report("OLD", CIG_THUMB_Y, CIG_CURLS[1])

    # the old pad, for keeping the look
    sh0 = shells["thickest"]
    v0, seg0 = sh0.thumb_pts(palm_m, CIG_THUMB_Y, CIG_CURLS[1])
    pad0 = v0[seg0 == 2].mean(0)
    best = []
    for ty, c1, c2, c3 in itertools.product(range(int(CIG_THUMB_Y) - 25, int(CIG_THUMB_Y) + 36, 5), range(CIG_CURLS[1][0] - 30, CIG_CURLS[1][0] + 11, 5),
                                            range(max(0, CIG_CURLS[1][1] - 35), CIG_CURLS[1][1] + 6, 5), range(max(0, CIG_CURLS[1][2] - 30), CIG_CURLS[1][2] + 6, 5)):
        gaps, worst_cig, by_filter = {}, 1.0, 0.0
        pad = None
        for k, sh in shells.items():
            v, seg = sh.thumb_pts(palm_m, ty, (c1, c2, c3))
            gaps[k] = sh.quick(v[seg >= 1])
            worst_cig = min(worst_cig, float(cig(v).min()))
            loc = fit.to_local(v, cp, cr)
            by_filter = max(by_filter, float(np.max(np.where((np.hypot(loc[:, 0], loc[:, 1]) < 0.015) & (loc[:, 2] < 0.008), 0.008 - loc[:, 2], 0.0))))
            if k == "thickest":
                pad = v[seg == 2].mean(0)
        miss = float(np.linalg.norm(pad - pad0))
        # resting ON the hand, not in it and not held off it: the default glove touching (0.5-3 mm), the thickest pressing 1.5 mm at most
        # (a padded glove gives: grasp.Probe.SQUASH's rule), the thinnest never inside; clear of the shaft, off the filter end; then as
        # near the old pad as that allows, joints alike and moderate (a curled tip over a straight middle joint is the "folded" look)
        score = (500 * max(0.0, 0.0005 - gaps["default"]) + 500 * max(0.0, -0.0015 - gaps["thickest"]) + 500 * max(0.0, 0.0002 - gaps["thinnest"])
                 + 20 * max(0.0, gaps["default"] - 0.003)
                 + 400 * max(0.0, 0.001 - worst_cig) + 50 * by_filter + miss
                 + 0.0002 * abs(c2 - c3) + 0.0003 * max(0, c3 - 40) + 0.0003 * max(0, c2 - 45))
        best.append((score, (ty, (c1, c2, c3)), min(gaps.values()), worst_cig, miss, gaps))
    best.sort(key=lambda x: x[0])
    print("top by the quick test:", flush=True)
    for b in best[:6]:
        print(f"  score {b[0]:.4f} thumb_y {b[1][0]} curls {b[1][1]}: hand gap " + ", ".join(f"{k} {g * 1000:+.1f}" for k, g in b[5].items()) +
              f" mm, cigarette {b[3] * 1000:+.1f} mm, pad moved {b[4] * 1000:.1f} mm", flush=True)
    for b in best[:3]:
        report("NEW?", b[1][0], b[1][1])
    ty, curls = best[0][1]
    print()
    print(f"CIG_CURLS[1] = {curls}")
    print(f"CIG_THUMB_Y = {float(ty):.1f}")


if __name__ == "__main__":
    main()
