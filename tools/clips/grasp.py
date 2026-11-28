"""Grips and contacts fitted on the game's glove mesh, not on the bones.

The glove is thick: 10-13 mm from a finger's bone line to its surface, ~13.5 mm round the thumb, and the thumb's skin
ends ~7 mm short of its last bone's end (measured on the skinned mesh). Fits that put a bone tip on a target (pass 2's
fit_thumb with a 1.2 mm pad) leave the visible thumb a centimetre inside the wheel or the lid. Here every candidate pose
is written into a clip row, skinned (the same skinning the previews use), and measured against the part's own mesh:

  Probe.verts(hands)                      glove vertices for {side: Hand}
  Probe.signed(V, labels, part)           per finger: deepest penetration (< 0) or nearest gap (> 0), metres
  close_fingers(...)                      each finger curled until its glove meets the part (a grasp, not a guess)
  touch(...)                              a thumb (or finger) pad brought onto a point of a part, by its skin
"""
import itertools
import os

import numpy as np

import choreo
import contact
import preview
import rigfk
from choreo import Hand
from style_classic import with_

DIGITS = {1: "thumb", 2: "index", 3: "middle", 4: "ring", 5: "little"}
CACHE = None          # a folder: fits are kept there by their inputs, so a rerun only fits what changed
# The thumb's natural range (visual pass stage 3, Joel 2026-11-27: "~90 deg thumb bends look wrong"). The touch grid ran
# both outer joints to 70-75 deg (its top) to put the pad on spots the hand placement didn't bring in reach: every Zibbo and
# SurvL frame held a hooked thumb. Now a joint past its easy bend costs THUMB_BEND_COST m per degree (10 deg ~ 3 mm of pad
# error), and the grid stops at the hard limits: a spot out of natural reach shows as pad error (the hand or the tool has
# to move), never as a forced joint. j2 = the thumb's MCP (curls[1][1]), j3 its IP (curls[1][2]).
THUMB_EASY = (35.0, 45.0)
THUMB_HARD = (55, 62)
THUMB_BEND_COST = float(os.environ.get("THUMB_BEND_COST", "0.0003"))
NEAR_COST = float(os.environ.get("NEAR_COST", "0.00004"))   # continuity with the previous swept frame, m per degree


def thumb_bend(b, c):
    """Degrees past the thumb's easy bends (MCP b, IP c; hyperextension past -10 counts too)."""
    return max(0.0, b - THUMB_EASY[0]) + max(0.0, c - THUMB_EASY[1]) + max(0.0, -10.0 - c) + max(0.0, -10.0 - b)


def _key(*parts):
    import hashlib
    h = hashlib.sha1()
    for p in parts:
        if isinstance(p, Hand):
            p = (p.pos, p.fingers, p.palmar, p.hint, sorted(p.curls.items()), sorted(p.spreads.items()), p.thumb_y)
        if isinstance(p, np.ndarray):
            h.update(np.round(p, 6).tobytes())
        elif isinstance(p, (list, tuple)):
            h.update(_key(*p).encode())
        else:
            h.update(repr(round(p, 6) if isinstance(p, float) else p).encode())
    return h.hexdigest()


def _cached(key, make):
    import pickle
    if CACHE is None:
        return make()
    os.makedirs(CACHE, exist_ok=True)
    path = os.path.join(CACHE, key + ".pkl")
    if os.path.exists(path):
        with open(path, "rb") as fh:
            return pickle.load(fh)
    out = make()
    with open(path, "wb") as fh:
        pickle.dump(out, fh)
    return out


FIT_THREADS = int(os.environ.get("FIT_THREADS", str(max(1, min(8, (os.cpu_count() or 2) - 2)))))   # threads share memory: a few hundred KB each
_POOL = None


def _pool():
    global _POOL
    if _POOL is None and FIT_THREADS > 1:
        from concurrent.futures import ThreadPoolExecutor
        _POOL = ThreadPoolExecutor(max_workers=FIT_THREADS)
    return _POOL


def _best_of(judge, cands):
    """judge(a, b, c, ty) over the candidates, the lowest cost (first wins ties, as a sequential loop), as
    (cost, hand, skins, d, (a, b, c, ty))."""
    pool = _pool()
    results = list(pool.map(lambda c: judge(*c), cands)) if pool is not None and len(cands) > 1 else [judge(*c) for c in cands]
    best = None
    for c, r in zip(cands, results):
        if best is None or r[0] < best[0]:
            best = r + (tuple(c),)
    return best


def say(msg):
    print(msg, flush=True)


class Probe:
    """Skins candidate poses on several hands meshes at once (handset.FIT: the thickest; a fit must hold for each)."""

    # how far the thickest gloves may press into a tool while the default one touches it (a padded glove compressing;
    # the thickest thumbs are ~5 mm fatter than the default's, so at 1.5 mm the default hovered 3-4 mm off every
    # contact; 3 mm is also the clipping checks' threshold)
    SQUASH = 0.003

    def __init__(self, scene, rig, chans, base_row, hands, ref=None):
        """hands: the meshes; ref: the index of the one contacts are aimed with (the default hands), the others only
        bound how far in they may go (SQUASH)."""
        self.scene, self.rig = scene, rig
        self.ref = len(hands) - 1 if ref is None else ref
        self.idx = {(p, a): ix for p, a, ix in chans}
        self.base = base_row.copy()
        self.hands = hands
        self.calls = 0

    def verts(self, hands):
        """[glove vertices (root frame) per hands mesh] for {side: Hand}."""
        row = self.base.copy()
        choreo.write_frame(self.rig, self.idx, row, hands, {}, {})
        self.calls += 1
        pose = rigfk.Pose(self.rig.rest, self.rig.parent, self.scene.chans, row[None, :].copy())
        preview.twist_relax(pose, 0, self.rig.rest)
        mats = preview.bone_mats(pose, 0, self.rig.rest, None)
        return [h.skin(mats) for h in self.hands]

    def mask(self, k, side, digit=None, segs=(1, 2, 3)):
        labels = self.hands[k].labels
        if digit is None:
            return np.array([l.startswith(side) and l != "arm" for l in labels])
        if digit == "palm":
            return labels == f"{side}palm"
        names = {f"{side}{DIGITS[digit]}{j}" for j in segs}
        return np.isin(labels, list(names))

    def worst(self, Vs_list, side, digit, parts, segs=(1, 2, 3)):
        """The most penetrating (or nearest) of the bounding meshes (all but the reference), for a digit against parts."""
        return min(Probe.signed(V[self.mask(k, side, digit, segs)], p) for k, V in enumerate(Vs_list) if k != self.ref for p in parts)

    def at_ref(self, Vs_list, side, digit, parts, segs=(1, 2, 3)):
        """The reference (default) hands' digit against parts: its penetration (< 0) or gap."""
        k = self.ref
        return min(Probe.signed(Vs_list[k][self.mask(k, side, digit, segs)], p) for p in parts)

    @staticmethod
    def signed(Vs, part):
        """(deepest penetration as a negative number, or the nearest gap) of points Vs against a part (verts, tris)."""
        pv, pt = part
        if len(Vs) == 0:
            return np.inf
        lo, hi = pv.min(0), pv.max(0)
        sel = contact.near(Vs, lo, hi, 0.03)
        if not sel.any():
            return np.inf
        P = Vs[sel]
        A, B, C = pv[pt[:, 0]], pv[pt[:, 1]], pv[pt[:, 2]]
        close = contact.near(P, lo, hi, 0.004)
        if close.any():
            w = contact.winding(P[close], pv, pt)
            inside = P[close][w > 0.5]
            if len(inside):
                return -float(contact.point_tri_distance(inside, A, B, C).max())
        return float(contact.point_tri_distance(P, A, B, C).min())


def curl_pattern(c):
    """A natural flexion at closure c (0 open .. 1 a fist round ~2 cm): proximal, middle, distal (degrees)."""
    return (8 + 72 * c, 10 + 88 * c, 6 + 58 * c)


def close_fingers(probe, side, h, parts, digits=(2, 3, 4, 5), press=0.0008, other=None, steps=np.arange(0.0, 1.31, 0.05)):
    """Each finger curled until its glove first meets any of the parts (world verts, tris), pressing `press` m into it:
    the largest closure whose deepest penetration is <= press. Fingers that never reach a part stay at the closure
    where they come nearest. Returns (hand, {digit: (closure, signed distance)})."""
    names = [hm.name for hm in probe.hands]
    key = _key("close v4", probe.SQUASH, side, h, [p[0] for p in parts], digits, press, names, other.get("R") if other else 0, probe.ref)
    return _cached(key, lambda: _close(probe, side, h, parts, digits, press, other, steps))


def _close(probe, side, h, parts, digits, press, other, steps):
    best = {d: None for d in digits}
    for c in steps:
        hh = with_(h, curls={d: curl_pattern(c) for d in digits})
        hands = {side: hh}
        if other is not None:
            hands.update(other)
        Vl = probe.verts(hands)
        for d in digits:
            s_ref = probe.at_ref(Vl, side, d, parts)
            s = probe.worst(Vl, side, d, parts)
            if s >= -probe.SQUASH and s_ref >= -press:
                best[d] = (float(c), s_ref)
    curls = {d: curl_pattern(best[d][0] if best[d] is not None else 0.0) for d in digits}
    return with_(h, curls=curls), best


def touch(probe, style, side, h, digit, target, normal, part, other=None, label=None, press=0.0, keep=30, clear=False, near=None):
    """The thumb's pad onto `target` (camera frame) on a part with outward `normal`, judged on the skinned glove meshes:
    every thumb pose of the bone grid is ranked by its last bone's tip against the point a pad's thickness off the
    target, the best `keep` are skinned (every FIT mesh), and the one whose skin comes nearest the target without any
    mesh's thumb going into the part (more than `press`: a lever pushed in) wins; then a finer search round it.
    Aiming a bone tip alone (pass 2, and this module's first try) left the skin 4-6 mm inside a lid or 3-14 mm off a
    lever: the skin ends ~7 mm short of the bone's end, and the thumb's middle segment is often what meets the part."""
    names = [hm.name for hm in probe.hands]
    key = _key(("touch v9" if clear else "touch v8") if digit == 1 else ("touch v7" if clear else "touch v6"), THUMB_BEND_COST if digit == 1 else 0, probe.ref, probe.SQUASH, side, h, digit, np.asarray(target, float), np.asarray(normal, float), part[0], press, keep, names, clear, near if near is not None else 0, NEAR_COST if near is not None else 0)
    hh, rep = _cached(key, lambda: _touch(probe, style, side, h, digit, target, normal, part, other, press, keep, clear, near))
    if label:
        style.reports.setdefault("touch", {})[label] = rep
    say(f"    fit {label or 'contact'}: {rep}")
    return hh, rep


def _touch(probe, style, side, h, digit, target, normal, part, other, press, keep, clear=False, near=None):
    t = np.asarray(target, float)
    n = np.asarray(normal, float) / np.linalg.norm(normal)
    aim = t + n * 0.0125
    tr = probe.rig.to_root(t)
    grid = []
    thumb = digit == 1
    b_top, c_top = (THUMB_HARD[0], THUMB_HARD[1]) if thumb else (70, 70)
    for a, b, c, ty in itertools.product(range(-48, 49, 8), range(-10, b_top + 1, 5 if thumb else 10), range(0, c_top + 1, 6 if thumb else 10), range(-16, 49, 8)):
        hh = with_(h, curls={1: (a, b, c)}, thumb_y=float(ty))
        g = float(np.linalg.norm(style.thumb_tip(side, hh) - aim)) + (THUMB_BEND_COST * thumb_bend(b, c) if thumb else 0.0)
        if near is not None:
            g += NEAR_COST * (abs(a - near[0]) + abs(b - near[1]) + abs(c - near[2]) + abs(ty - near[3]))
        grid.append((g, a, b, c, ty))
    grid.sort()

    def judge(a, b, c, ty):
        hh = with_(h, curls={1: (a, b, c)}, thumb_y=float(ty))
        hands = {side: hh}
        if other is not None:
            hands.update(other)
        Vl = probe.verts(hands)
        s = probe.worst(Vl, side, digit, [part], (2, 3))
        s_ref = probe.at_ref(Vl, side, digit, [part], (2, 3))
        # and the part's own vertices behind the thumb's skin (a thin edge in the pad)
        pv = part[0]
        for k, V in enumerate(Vl):
            m = probe.mask(k, side, digit, (2, 3))
            n = contact.vertex_normals(V, probe.hands[k].tris)
            near_ = contact.near(pv, V[m].min(0), V[m].max(0), 0.002)
            if near_.any():
                depth = float(contact.inside_surface(pv[near_], V[m], n[m], max_d=0.008).max())
                if depth > 0.0:            # (nothing inside is no information: min(gap, -0) erased every real gap)
                    if k == probe.ref:
                        s_ref = min(s_ref, -depth)
                    else:
                        s = min(s, -depth)
        k = probe.ref
        pads = Vl[k][probe.mask(k, side, digit, (3,))]
        d = float(np.min(np.linalg.norm(pads - tr, axis=1)))
        over = max(0.0, -s - probe.SQUASH - press)               # a thick glove further in than a glove squashes
        if clear:
            # resting: the default glove's skin a millimetre off the tool; near the spot only as a tie-break
            cost = 20.0 * (over + max(0.0, -s_ref)) + abs(s_ref - 0.0008) + 0.1 * d
        else:
            cost = d + 6.0 * (over + max(0.0, -s_ref - press)) + (0.5 * max(0.0, s_ref - 0.0012) if press == 0.0 else 0.0)
        if near is not None:
            # continuity with the previous frame's thumb (a sweep keyed every frame): 0.15 mm per degree
            cost += NEAR_COST * (abs(a - near[0]) + abs(b - near[1]) + abs(c - near[2]) + abs(ty - near[3]))
        if thumb:
            if b > THUMB_HARD[0] or c > THUMB_HARD[1]:
                cost += 1.0
            cost += THUMB_BEND_COST * thumb_bend(b, c)
        return cost, hh, (s_ref, s), d

    best = None
    cands = [g[1:] for g in grid[:keep * (3 if clear else 1)]]
    if clear:
        # a resting thumb may also just lift off: when every pose near the spot crosses the tool (a box in a fist), a
        # thumb held clear of it beats one through it
        cands += [(-40, 0, 0, 45), (-30, 10, 10, 40), (-20, 10, 20, 35), (-40, 10, 10, 30), (-10, 0, 10, 45)]
    # the candidates are independent: judged on several cores (the skinning is numpy, which runs outside the GIL); the
    # first-best tie order is kept, so the result is identical to judging them one by one
    best = _best_of(judge, cands)
    a, b, c, ty = best[4]
    fine = [(a + da, b + db, c + dc, ty + dt) for da, db, dc, dt in itertools.product((-4, 0, 4), (-5, 0, 5), (-5, 0, 5), (-4, 0, 4))
            if not (da == db == dc == dt == 0)]
    r = _best_of(judge, fine)
    if r[0] < best[0]:
        best = r
    _, hh, (s_ref, s), d, (a, b, c, ty) = best
    rep = {"skin to part mm": round(s_ref * 1000, 1), "thickest mm": round(s * 1000, 1), "pad skin to target mm": round(d * 1000, 1)}
    if thumb:
        rep["thumb"] = (a, b, c, ty)
    return hh, rep
