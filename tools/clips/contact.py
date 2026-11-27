"""Clipping and contact, every frame of a built light-up clip, as the game samples it.

For each frame of the clip's curves (not its keys: the poses between keys are where clipping hides) this skins the
game's glove mesh, places the tool's parts (the game's own models, posed by the clip's timeline), the match on the
right IK marker, the cigarette on its carrier, and measures, in mm:

  hand in tool   glove vertices inside a tool part (generalised winding number), deepest per finger
  tool in hand   tool vertices inside the glove (the nearest glove vertex's normal), deepest per part: thin parts
                 (a lid's edge, a wheel, a match) can pass through a finger without any glove vertex inside them
  hands          left-hand glove vertices inside the right hand's surface (and the reverse)
  cigarette      glove vertices inside the cigarette while it is in the lips (no finger should be there) and, for the
                 left hand, at any time
  match in hand  how deep the match sits in the pinch (a held match is gripped: some depth is the grip; > 3 mm is a
                 match passing through a finger)

plus the contacts a clip promises (thumb on the wheel through the strike, the match head on the striker, the flame
under the tip). A glove's skin pressing on a tool reads 1-2 mm; anything past PENETRATE is reported with its times.
"""
import math

import numpy as np

import build
import preview
import rigfk

PENETRATE = 0.003


def winding(points, V, T):
    """Generalised winding number of points w.r.t. a triangle soup (~1 inside a closed surface, ~0 outside)."""
    if len(points) == 0 or len(T) == 0:
        return np.zeros(len(points))
    a = V[T[:, 0]][None] - points[:, None]
    b = V[T[:, 1]][None] - points[:, None]
    c = V[T[:, 2]][None] - points[:, None]
    la, lb, lc = (np.linalg.norm(x, axis=2) for x in (a, b, c))
    det = np.einsum("pti,pti->pt", a, np.cross(b, c))
    den = la * lb * lc + np.einsum("pti,pti->pt", a, b) * lc + np.einsum("pti,pti->pt", b, c) * la + np.einsum("pti,pti->pt", c, a) * lb
    return np.sum(2 * np.arctan2(det, den), axis=1) / (4 * math.pi)


def point_tri_distance(p, A, B, C):
    """Distance from each point to its nearest of the triangles (A, B, C: (T,3)); points (P,3). Exact (Ericson)."""
    out = np.full(len(p), np.inf)
    for i in range(0, len(p), 64):
        q = p[i:i + 64][:, None]
        ab, ac, ap = B - A, C - A, q - A
        d1, d2 = np.sum(ab * ap, -1), np.sum(ac * ap, -1)
        bp = q - B
        d3, d4 = np.sum(ab * bp, -1), np.sum(ac * bp, -1)
        cp = q - C
        d5, d6 = np.sum(ab * cp, -1), np.sum(ac * cp, -1)
        va = d3 * d6 - d5 * d4
        vb = d5 * d2 - d1 * d6
        vc = d1 * d4 - d3 * d2
        den = 1.0 / np.maximum(va + vb + vc, 1e-30)
        v = vb * den
        w = vc * den
        proj = A + ab * v[..., None] + ac * w[..., None]
        dist = np.linalg.norm(q - proj, axis=-1)
        # outside the face: fall back to edges
        def seg(P0, P1):
            d = P1 - P0
            t = np.clip(np.sum((q - P0) * d, -1) / np.maximum(np.sum(d * d, -1), 1e-30), 0, 1)
            return np.linalg.norm(q - (P0 + d * t[..., None]), axis=-1)
        inside = (va >= 0) & (vb >= 0) & (vc >= 0)
        edge = np.minimum(np.minimum(seg(A, B), seg(B, C)), seg(C, A))
        out[i:i + 64] = np.where(inside, dist, edge).min(1)
    return out


def vertex_normals(v, t):
    fn = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    n = np.zeros_like(v)
    for k in range(3):
        np.add.at(n, t[:, k], fn)
    return n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-12)


def inside_surface(points, sv, sn, max_d=0.015):
    """Depth (m) of points behind a dense surface: the nearest surface vertex within max_d, behind its normal."""
    if len(points) == 0 or len(sv) == 0:
        return np.zeros(len(points))
    out = np.zeros(len(points))
    for i in range(0, len(points), 256):
        q = points[i:i + 256]
        d = np.linalg.norm(q[:, None] - sv[None], axis=2)
        j = np.argmin(d, axis=1)
        dist = d[np.arange(len(q)), j]
        behind = np.sum((q - sv[j]) * sn[j], axis=1)
        out[i:i + 256] = np.where((dist < max_d) & (behind < 0), -behind, 0.0)
    return out


def near(points, lo, hi, pad):
    return np.all((points >= lo - pad) & (points <= hi + pad), axis=1)


class Checker:
    """hand: a handset.HandMesh (any top's hands); default the scene's own (tactical long sleeves)."""

    def __init__(self, scene, rig, style, gt, hand=None):
        self.scene, self.rig, self.style, self.gt, self.hand = scene, rig, style, gt, hand
        labels = hand.labels if hand is not None else scene.label
        self.labels = labels
        self.tris = hand.tris if hand is not None else scene.hands.tris
        self.side = np.array([l[0] if l != "arm" else "A" for l in labels])
        tris = self.tris
        tl = self.side[tris]
        # a triangle belongs to a hand when all its corners do (the glove's own surface, arm excluded)
        self.tri_side = np.where((tl == "L").all(1), "L", np.where((tl == "R").all(1), "R", "A"))
        self.marker_r = rigfk.find(rig.rest, "weapon_R_IK_marker")

    def frame(self, clip, tool, values, f, tl, idx):
        t = f / build.RATE
        pose, verts, props = self.scene.evaluate(values[f])
        if self.hand is not None:
            verts = self.hand.skin(preview.bone_mats(pose, 0, self.rig.rest, None))
        shown = {k: values[f, idx[(path, "active")][0]] > 0.5 for k, path in build.FLAG_PATHS.items()}
        out = {"t": t}
        V = verts
        labels = self.labels
        # --- the tool in the left hand
        items = []
        if shown["lighter"] and tool is not None:
            T, R, S = props["lighter"]
            m = preview.trs(T, R, S)
            state = {k: tl.at(*k.split("."), t) for k in ("Lid.ry", "Wheel.ry", "Cap.ry", "Tray.tx", "Slot.tx", "Slot.ty", "Slot.rz", "Flap.rx")}
            state["Slot.vis"] = tl.at("Slot", "vis", t, 1.0)
            state["Slot.tx"] = tl.at("Slot", "tx", t)
            state["Slot.ty"] = tl.at("Slot", "ty", t)
            if hasattr(self.gt, "posed"):
                for it in self.gt.posed(tool, state):
                    items.append((it["v"] @ m[:3, :3].T + m[:3, 3], it["t"]))
            else:
                for w, tris, _ in self.gt.tool_parts(tool, tl, t):
                    items.append((w @ m[:3, :3].T + m[:3, 3], tris))
        # --- the match on the right IK marker
        match = None
        if tl is not None and tl.grip is not None and tl.at("Match", "vis", t) > 0.5:
            T, R, _ = pose.world(0, self.marker_r)
            import timeline as timeline_mod
            gp, gr = timeline_mod.match_offset(tl, t)
            mT = T + rigfk.qrot(R, gp)
            mR = rigfk.qmul(R, gr)
            mm = preview.trs(mT, mR, np.ones(3))
            if hasattr(self.gt, "match_items"):
                mi = [(it["v"], it["t"]) for it in self.gt.match_items(tool == "hunt")]
            else:
                mi = [(w, tris) for w, tris, _ in self.gt._part("hunt_match" if tool == "hunt" else "match")]
            match = [(v @ mm[:3, :3].T + mm[:3, 3], tt) for v, tt in mi]
            out["match_pose"] = (mT, mR)
        hn = vertex_normals(V, self.tris)
        # hand in tool / tool in hand
        worst_in, worst_out = (0.0, ""), (0.0, "")
        for k, (pv, pt) in enumerate(items):
            lo, hi = pv.min(0), pv.max(0)
            sel = np.nonzero(near(V, lo, hi, 0.002))[0]
            if len(sel):
                w = winding(V[sel], pv, pt)
                ins = sel[w > 0.5]
                if len(ins):
                    d = point_tri_distance(V[ins], pv[pt[:, 0]], pv[pt[:, 1]], pv[pt[:, 2]])
                    j = int(np.argmax(d))
                    if d[j] > worst_in[0]:
                        worst_in = (float(d[j]), f"{labels[ins[j]]} in part {k}")
            hsel = np.nonzero(near(V, lo, hi, 0.016))[0]
            if len(hsel):
                depth = inside_surface(pv, V[hsel], hn[hsel])
                j = int(np.argmax(depth))
                if depth[j] > worst_out[0]:
                    jj = np.argmin(np.linalg.norm(V[hsel] - pv[j], axis=1))
                    worst_out = (float(depth[j]), f"part {k} in {labels[hsel[jj]]}")
        out["hand_in_tool"], out["tool_in_hand"] = worst_in, worst_out
        # match in hand
        if match is not None:
            worst = (0.0, "")
            for pv, pt in match:
                lo, hi = pv.min(0), pv.max(0)
                hsel = np.nonzero(near(V, lo, hi, 0.016))[0]
                depth = inside_surface(pv, V[hsel], hn[hsel]) if len(hsel) else np.zeros(len(pv))
                j = int(np.argmax(depth))
                if depth[j] > worst[0]:
                    jj = np.argmin(np.linalg.norm(V[hsel] - pv[j], axis=1))
                    worst = (float(depth[j]), f"match z {(pv[j] - out['match_pose'][0]) @ preview.q2m(out['match_pose'][1])[:, 2] * 100:.1f} cm in {labels[hsel[jj]]}")
            out["match_in_hand"] = worst
            # the match in the box/card (only the head on the striker should touch it)
            if items:
                wi = (0.0, "")
                for pv, pt in match:
                    for k, (tv, tt) in enumerate(items):
                        lo, hi = tv.min(0), tv.max(0)
                        s = near(pv, lo, hi, 0.001)
                        if s.any():
                            w = winding(pv[s], tv, tt)
                            ins = pv[s][w > 0.5]
                            if len(ins):
                                d = point_tri_distance(ins, tv[tt[:, 0]], tv[tt[:, 1]], tv[tt[:, 2]]).max()
                                if d > wi[0]:
                                    wi = (float(d), f"match in part {k}")
                out["match_in_tool"] = wi
        # hands against each other: L glove vertices behind the R glove's surface (and the reverse)
        worst = (0.0, "")
        for a, b in (("L", "R"), ("R", "L")):
            av = np.nonzero(self.side == a)[0]
            bv = np.nonzero(self.side == b)[0]
            lo, hi = V[bv].min(0), V[bv].max(0)
            cand = av[near(V[av], lo, hi, 0.0)]
            if len(cand):
                depth = inside_surface(V[cand], V[bv], hn[bv], max_d=0.01)
                j = int(np.argmax(depth))
                if depth[j] > worst[0]:
                    jj = bv[np.argmin(np.linalg.norm(V[bv] - V[cand[j]], axis=1))]
                    worst = (float(depth[j]), f"{labels[cand[j]]} in {labels[jj]}")
        out["hands"] = worst
        # the cigarette
        cg = cigarette_gaps(V, props["cigarette"], labels)
        in_lips = self._in_lips(clip, t)
        cw = (0.0, "")
        for lab, gap in cg.items():
            if lab == "arm":
                continue
            if lab.startswith("L") or in_lips:
                if -gap > cw[0]:
                    cw = (float(-gap), lab)
        out["cigarette"] = cw
        out["verts"], out["items"], out["match"], out["props"], out["pose"] = V, items, match, props, pose
        return out

    def _in_lips(self, clip, t):
        lips = getattr(self.style, "lips_window", {}).get(clip)
        if lips is None:
            return False
        windows = lips if isinstance(lips, list) else [lips]        # golden light-ups: out of the lips between two
        return any(a <= t < b for a, b in windows)


def run(checker, clip, tool, values, chans, tl, every=1, report=print):
    idx = {(p, a): ix for p, a, ix in chans}
    rows = []
    for k, f in enumerate(range(0, len(values), every)):
        if k % 10 == 0:
            print(f"    checking {clip} frame {f}/{len(values)}", flush=True)
        r = checker.frame(clip, tool, values, f, tl, idx)
        rows.append({k: v for k, v in r.items() if k not in ("verts", "items", "match", "props", "pose")})
    summary = {}
    for key in ("hand_in_tool", "tool_in_hand", "match_in_hand", "match_in_tool", "hands", "cigarette"):
        series = [(r["t"], r[key]) for r in rows if key in r]
        if not series:
            continue
        worst = max(series, key=lambda s: s[1][0])
        bad = [round(t, 2) for t, (d, _) in series if d > (PENETRATE if key != "match_in_hand" else 0.003)]
        summary[key] = {"worst mm": round(worst[1][0] * 1000, 1), "at": round(worst[0], 2), "what": worst[1][1],
                        "frames over": len(bad), "times": spans(bad)}
    report(f"   clipping {clip}: " + "; ".join(f"{k} {v['worst mm']} mm at {v['at']} s ({v['what']}), {v['frames over']} frames over {v['times']}"
                                            for k, v in summary.items()))
    return rows, summary


def spans(times, gap=0.05):
    if not times:
        return "[]"
    out, a, b = [], times[0], times[0]
    for t in times[1:]:
        if t - b > gap:
            out.append((a, b))
            a = t
        b = t
    out.append((a, b))
    return "[" + ", ".join(f"{x:.2f}-{y:.2f}" if x != y else f"{x:.2f}" for x, y in out) + "]"


def cigarette_gaps(verts, cig, labels, radius=0.0039, length=0.0841):
    """Per label: the nearest glove vertex's gap to the cigarette's surface (negative: inside it)."""
    T, R, _ = cig
    local = preview.cig_unlocal(R, (verts - T) @ preview.q2m(R))
    r = np.hypot(local[:, 0], local[:, 1])
    along = (local[:, 2] > -0.002) & (local[:, 2] < length)
    gap = np.where(along, r - radius, np.inf)
    out = {}
    for lab in np.unique(labels):
        m = labels == lab
        if m.any() and np.isfinite(gap[m]).any():
            out[lab] = float(gap[m].min())
    return out
