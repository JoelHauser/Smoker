"""The shield: the right hand cupped round the Crickent's flame, fitted on the glove skin against the left hand as it
finally holds the lighter.

style_classic.Classic.fit_shield (bone points, before the left hand was re-solved for its thumb) stays as the fallback for
a style with no glove probe. Its pose had 22-28 mm of the left index inside the right palm on every glove (frame_check,
2026-11-28): the bone points say nothing about the heel of the palm. A hand with fixed curls is rigid, so every candidate is
one skinned hand moved: thousands can be judged on the skin itself. The winner of the refined candidates is the cheapest
whose glove crosses the left hand on none of the probe's meshes.
"""
import itertools
import math

import numpy as np
from scipy.spatial import cKDTree

import choreo
import contact
import grasp
import preview
import rigfk
import style_classic as sc

CROSS_OK = 0.0005


def fit(style, left):
    """(hand, report): cached by the left hand, the lighter's grip and this file's version."""
    return grasp._cached(grasp._key("shield v1", left, np.asarray(style.light_grip[0]), np.asarray(style.light_grip[1])),
                         lambda: _fit(style, left))


def _fit(style, left):
    import frame_check as fc
    finals, n = fit_shield_skin(style, left)
    probe = style.probe
    first = None
    for cost, h, t, _, wrist in finals:
        cross = []
        for k, hm in enumerate(probe.hands):
            V = probe.verts({"L": left, "R": h})[k]
            cross.append(fc.hands_crossing(V, hm, fc.arm_sides(hm), np.asarray(hm.labels))[0])
        rep = dict(t, cost=round(float(cost), 1), wrist=[float(w) for w in wrist], candidates=n, cross_mm=round(max(cross) * 1000, 1))
        grasp.say(f"    shield candidate {rep}")
        if first is None:
            first = (h, rep)
        if max(cross) <= CROSS_OK:
            return h, rep
    return first


def fit_shield_skin(self, left):
    """self: Tools. left: the final lit left hand."""
    import frame_check
    rig, probe = self.rig, self.probe
    SQ, cp, ax = choreo.SQ, rig.cam_pos, rig.cam_axes
    cam = lambda P: (P * SQ - cp) @ ax
    pose = self.tool_pose(left, self.light_grip)
    M = preview.q2m(pose[1])
    k = probe.ref
    Vl = probe.verts({"L": left})[k]
    hm = probe.hands[k]
    lab_ = np.asarray(hm.labels)
    nl = contact.vertex_normals(Vl, hm.tris)
    Ls = np.nonzero(frame_check.arm_sides(hm) == "L")[0]
    up = self.up
    nozzle = pose[0] + M @ sc.NOZZLE
    flame = nozzle + up * 0.010
    tip = np.asarray(self.tip_light); lips = np.asarray(self.lip_light[0])
    Ls = Ls[np.linalg.norm(Vl[Ls] - flame, axis=1) < 0.16]
    Pl, Nl = Vl[Ls], nl[Ls]
    tree = cKDTree(Pl)
    flame_c, tip_c = rig.to_cam(flame), rig.to_cam(tip)
    dirs = []
    for az in range(0, 360, 20):
        for el in (-15, 0, 15, 30):
            a_, e_ = math.radians(az), math.radians(el)
            dirs.append((math.cos(e_) * math.cos(a_), math.sin(e_), math.cos(e_) * math.sin(a_)))
    dirs = np.array(dirs)
    exposed = dirs[dirs @ (-flame_c / np.linalg.norm(flame_c)) < 0.3]
    def blocked(Pc):
        Q = Pc - flame_c
        d = np.linalg.norm(Q, axis=1)
        q = Q[(d > 0.008) & (d < 0.09)]
        if not len(q): return np.zeros(len(exposed), bool)
        u = q / np.linalg.norm(q, axis=1)[:, None]
        return (exposed @ u.T).max(1) > math.cos(math.radians(9))
    left_block = blocked(cam(Pl))
    ts = np.array([flame_c, tip_c]); tn = np.linalg.norm(ts, axis=1)
    lo, hi = np.array([-14.3, -7.35, -56.4]) * self.CK, np.array([14.3, 7.35, 56.4]) * self.CK
    clouds = {}
    base = self.shield
    for name, (curls, spreads) in {"shield": (sc.SHIELD, sc.SHIELD_SPREAD), "cup": (sc.SHIELD_CUP, sc.SHIELD_CUP_SPREAD)}.items():
        h = sc.Hand(base.pos, base.fingers, base.palmar, base.hint, curls, spreads)
        V = probe.verts({"R": h})[k]
        Rs = np.nonzero((frame_check.arm_sides(hm) == "R") & (np.linalg.norm(V - rig.to_root(h.pos), axis=1) < 0.21))[0]
        T, R = rig.to_root(h.pos), preview.q2m(choreo.palm_rotation(rig, h.fingers, h.palmar))
        clouds[name] = ((V[Rs] - T) @ R, curls, spreads)
    def evaluate(h, cloud, full=False):
        T, R = rig.to_root(h.pos), preview.q2m(choreo.palm_rotation(rig, h.fingers, h.palmar))
        P = cloud @ R.T + T
        # lighter box
        q = np.abs((P - pose[0]) @ M - (lo + hi) / 2) - (hi - lo) / 2
        sd = np.linalg.norm(np.maximum(q, 0), axis=1) + np.minimum(q.max(1), 0)
        d_light = float(sd.min())
        d_flame = float(np.linalg.norm(P - flame, axis=1).min())
        ab = tip - lips; u = np.clip((P - lips) @ ab / (ab @ ab), 0, 1)
        d_cig = float(np.linalg.norm(P - (lips + u[:, None] * ab), axis=1).min()) - 0.0039
        c = 90e2 * max(0, 0.003 - d_light) + 30e2 * max(0, 0.013 - d_flame) + 8e2 * max(0, d_flame - 0.026) + 30e2 * max(0, 0.004 - d_cig)
        Pc = cam(P)
        near = Pc[(Pc[:, 2] > 0.02)]
        n = np.linalg.norm(near, axis=1)
        for t_, tn_ in zip(ts, tn):
            m = n < tn_ - 0.003
            if m.any():
                ang = np.degrees(np.arccos(np.clip((near[m] / n[m, None]) @ (t_ / tn_), -1, 1))).min()
                c += 60 * max(0.0, 3.0 - ang)
        cov = blocked(Pc); both = float((cov | left_block).mean())
        c += 140 * (1 - both)
        # (the skin cloud above the tip would read as a hand hovering over the cigarette)
        c += 20 * max(0.0, (Pc[:, 1].max() - tip_c[1]) * 100 - 3.5)
        if c > best[0] + (60 if pool is not None else 0): return c, None
        d, j = tree.query(P, distance_upper_bound=0.05)
        ok = np.isfinite(d)
        gap = 0.05
        if ok.any():
            s = np.einsum("ij,ij->i", P[ok] - Pl[j[ok]], Nl[j[ok]])
            sg = np.where((s < 0) & (d[ok] < 0.035), -d[ok], d[ok])
            gap = float(sg.min())
        c += 120e2 * max(0, 0.0025 - gap) if gap >= 0 else 30 + 120e2 * (0.0025 - gap)
        return c, dict(cover_right=round(float(cov.mean()), 2), cover_both=round(both, 2), left_gap_mm=round(gap * 1000, 1), lighter_mm=round(d_light * 1000, 1),
                       flame_cm=round(d_flame * 100, 1), cig_mm=round(d_cig * 1000, 1))
    best = [1e9]
    pool = []
    palmars = [sc.nrm((-1.0, a, b)) for a in (-0.4, 0.0, 0.4) for b in (-0.6, -0.2, 0.2)] + [sc.nrm((-0.7, a, -0.7)) for a in (-0.4, 0.0, 0.4)]
    def consider(h, cloud):
        nonlocal pool
        c0 = self.cost("R", h)
        if c0 >= best[0] + (60 if pool is not None else 0): return
        c, t = evaluate(h, cloud)
        if pool is not None and t is not None:
            pool.append((c + c0, h, cloud))
        if t is not None and c + c0 < best[0]:
            best[:] = [c + c0, h, t, cloud, tuple(float(x) for x in self.wrist("R", h))]
    # coarse on a thinned cloud
    for name, (cloud, curls, spreads) in clouds.items():
        for dx, dy, dz in itertools.product((0.02, 0.04, 0.06, 0.08), (-0.06, -0.035, -0.01, 0.015), (-0.02, 0.01, 0.04, 0.07)):
            for palmar in palmars:
                ref = sc.nrm(np.array([0, 0, 1.0]) - palmar * palmar[2])
                for ang in range(0, 360, 30):
                    f = sc.rodrigues(ref, palmar, ang)
                    if f[2] < 0.2 and f[0] > -0.3: continue
                    consider(sc.Hand(flame_c + np.array([dx, dy, dz]), sc.nrm(f), palmar, (0.75, -0.65, 0.05), curls, spreads), cloud[::3])
    coarse = best[2], best[0]
    pool.sort(key=lambda r: r[0])
    starts, n = [], len(pool)
    for c, h, cl in pool:
        if all(np.linalg.norm(h.pos - o.pos) > 0.012 or float(h.palmar @ o.palmar) < 0.85 or float(h.fingers @ o.fingers) < 0.85 for _, o, _ in starts):
            starts.append((c, h, cl))
        if len(starts) >= 24: break
    pool = None
    finals = []
    for c, h, cl in starts:
        full = next(f for f, cu, sp in clouds.values() if f[::3].shape == cl.shape and np.allclose(f[::3][:5], cl[:5]))
        best[:] = [1e9, h]
        for step in (0.012, 0.007, 0.004, 0.002):
            h0 = best[1]
            b0 = best[0]
            for d in itertools.product((-step, 0, step), repeat=3):
                for fl, tw in itertools.product((-12, 0, 12) if step > 0.004 else (-5, 0, 5), repeat=2):
                    consider(sc.turned(h0, flex=fl, dev=tw, move=d), full[::2])
        finals.append(list(best))
    finals.sort(key=lambda r: r[0])
    return finals, n
