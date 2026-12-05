"""A thumb inside its own hand: what frame_check can't see (it tests one hand against the other only). Joel 2026-12-04, V grip
screenshot: the right thumb's tip pushed into the curled ring finger / palm; every grip audit passed, none measured it.

    python -I tools/clips/self_check.py --spt H:/SPT4.1.X --bundle unity/Build/smoker.bundle --out FILE [--only a,b] [--grep v]
        [--gloves default,thickest,thinnest] [--every 2] [--jobs 6]

Per clip and glove, per hand: the deepest a vertex of the thumb's two outer segments goes inside the rest of the same glove (that hand's
whole surface but the thumb's own triangles, sleeve included: a shell open only where the thumb leaves it and at the elbow). Inside = the
generalised winding number > 0.6 (the opening at the thumb's root reads ~0.5 beside it), depth = the distance to that shell. Also the
same for each long finger's tip segment against the palm (a fist pressing its nails through the palm)."""
import argparse
import multiprocessing as mp
import os
import sys

import numpy as np
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import contact  # noqa: E402
import frame_check as FC  # noqa: E402
import handset  # noqa: E402
import preview  # noqa: E402
import rigfk  # noqa: E402

NEAR = 0.006          # only thumb vertices this close to the shell are tested (the rest can't be inside it)
WIND = 0.6


def setup(hm):
    sides = FC.arm_sides(hm)
    labels = np.asarray(hm.labels).astype(str)
    out = {}
    for s in "LR":
        thumb_v = np.nonzero(np.isin(labels, [f"{s}thumb2", f"{s}thumb3"]))[0]
        is_thumb = np.char.startswith(labels, f"{s}thumb")
        tris = hm.tris[(sides[hm.tris] == s).all(1) & ~is_thumb[hm.tris].any(1)]
        palm_tris = hm.tris[(labels[hm.tris] == f"{s}palm").all(1)]
        tips = np.nonzero(np.isin(labels, [f"{s}{d}3" for d in ("index", "middle", "ring", "little")]))[0]
        out[s] = (thumb_v, tris, tips, palm_tris)
    return labels, out


def depth(V, pts, tris, labels):
    """(depth m, label of the nearest shell vertex) of the deepest of pts inside the shell tris; (0, '') if none."""
    if not len(pts) or not len(tris):
        return 0.0, ""
    sv = np.unique(tris)
    tree = cKDTree(V[sv])
    d, j = tree.query(V[pts])
    cand = pts[d < NEAR]
    if not len(cand):
        return 0.0, ""
    w = np.concatenate([contact.winding(V[cand[i:i + 32]], V, tris) for i in range(0, len(cand), 32)])
    ins = cand[w > WIND]
    if not len(ins):
        return 0.0, ""
    A, B, C = V[tris[:, 0]], V[tris[:, 1]], V[tris[:, 2]]
    dd = contact.point_tri_distance(V[ins], A, B, C)
    k = int(np.argmax(dd))
    near = sv[tree.query(V[ins[k]])[1]]
    return float(dd[k]), f"{labels[ins[k]]} in {labels[near]}"


def job(a):
    spt, bundle, clip, label, rel, every = a
    rig, tree, values, chans = FC.load_clip(spt, bundle, clip)
    from author import BASE
    import lab
    scene = lab.Scene(spt, BASE, rig, chans)
    hm = handset.load(spt, [rel])[0]
    labels, parts = setup(hm)
    worst = {k: (0.0, "", 0.0) for k in ("Rthumb", "Lthumb", "Rtips", "Ltips")}
    over = {k: 0 for k in worst}
    when = {k: [] for k in worst}
    for f in range(0, len(values), every):
        pose, _, _ = scene.evaluate(values[f])
        V = hm.skin(preview.bone_mats(pose, 0, rig.rest, None))
        for s in "LR":
            thumb_v, tris, tips, palm_tris = parts[s]
            for key, pts, sh in ((f"{s}thumb", thumb_v, tris), (f"{s}tips", tips, palm_tris)):
                d, what = depth(V, pts, sh, labels)
                if d > 0.0015:
                    over[key] += 1
                    when[key].append(f * FC.DT)
                if d > worst[key][0]:
                    worst[key] = (d, what, f * FC.DT)
    def spans(ts):
        out, a, b = [], None, None
        for t in ts:
            if a is None or t - b > 3 * every * FC.DT:
                if a is not None:
                    out.append(f"{a:.2f}-{b:.2f}")
                a = t
            b = t
        if a is not None:
            out.append(f"{a:.2f}-{b:.2f}")
        return ", ".join(out)
    lines = [f"{k}: deepest {w[0] * 1000:.1f} mm ({w[1]}) at {w[2]:.2f} s; frames past 1.5 mm {over[k]}" +
             (f" (s: {spans(when[k])})" if when[k] else "") for k, w in worst.items() if w[0] > 0]
    return clip, label, lines or ["clear"]


def clip_names(bundle):
    import UnityPy
    env = UnityPy.load(bundle)
    return sorted(o.read_typetree()["m_Name"] for o in env.objects if o.type.name == "AnimationClip")


def is_v(name):
    return not any(t in name for t in ("_pinch", "_cupped"))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    ap.add_argument("--bundle", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--only")
    ap.add_argument("--grep", help="v: every V-grip clip; else a substring")
    ap.add_argument("--gloves", default="default,thickest,thinnest")
    ap.add_argument("--every", type=int, default=2)
    ap.add_argument("--jobs", type=int, default=6)
    a = ap.parse_args()
    names = a.only.split(",") if a.only else clip_names(a.bundle)
    if a.grep == "v":
        names = [n for n in names if is_v(n)]
    elif a.grep:
        names = [n for n in names if a.grep in n]
    gl = a.gloves.split(",")
    jobs = [(a.spt, a.bundle, c, g, FC.GLOVES[g], a.every) for c in names for g in gl]
    res = {}
    with mp.Pool(min(a.jobs, len(jobs))) as pool:
        for clip, label, out in pool.imap_unordered(job, jobs):
            res[(clip, label)] = out
            print(f"{clip} [{label}] {out[0] if len(out) == 1 else ' | '.join(out)} ({len(res)}/{len(jobs)})", flush=True)
            with open(a.out, "w") as fh:
                for c in names:
                    for g in gl:
                        if (c, g) in res:
                            fh.write(f"{c} [{g}]\n" + "".join(f"   {x}\n" for x in res[(c, g)]))


if __name__ == "__main__":
    main()
