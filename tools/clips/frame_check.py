"""Every frame of the built clips, every glove: what touches or crosses what, straight from a bundle (no style solve).

    python -I tools/clips/frame_check.py --spt H:/SPT4.1.X --bundle unity/Build/smoker.bundle --art .work/art_flap2 \
        --out FILE [--only clip,clip] [--gloves default,thickest,thinnest] [--jobs 10]

tool_checks.py knows only the tool clips and samples every 2nd/3rd frame; grip_audit.py every other frame and only held
ones. This covers the golden light-ups on every lighter (the Crickent's too), the discards with their frames in the air
and the plain light-ups, all frames, on the default, the thickest and the thinnest gloves:

  tool    glove in the lighter / lighter in the glove, past 3 mm (the Crickent: Tools.crickent_part, what its grip is fitted on)
  hands   one glove inside the other, past 3 mm
  alone   the cigarette in the lips or in the air (the clip's SmokerLips spans): any glove vertex inside it, past 3 mm
  press   the cigarette in the right hand: skin pressed into it (stage 2's accepted glove press: 2.3 mm)
  held    frames with fewer than two fingers within 1.5 mm of a held cigarette (floating)
  air     per SmokerLips span with the cigarette moving (a flight): the nearest skin, frame by frame (mm, label)
"""
import argparse
import json
import multiprocessing as mp
import os
import sys

import numpy as np
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build  # noqa: E402
import choreo  # noqa: E402
import cliplib  # noqa: E402
import contact  # noqa: E402
import gameview  # noqa: E402
import grip_audit  # noqa: E402
import handset  # noqa: E402
import lab  # noqa: E402
import rigfk  # noqa: E402
import timeline  # noqa: E402

PRESS_MM, TOUCH_MM, PEN_MM = 2.3, 1.5, 3.0
DT = 1.0 / build.RATE
LIGHT = ["smoker_start", "smoker_start_b", "smoker_start_c", "smoker_start_zibbo", "smoker_start_surv"]
CLIPS = [c + "_goldencig" for c in LIGHT] + ["smoker_flick", "smoker_flick_b", "smoker_flick_c"] + LIGHT
GLOVES = {"default": handset.DEFAULT, "thickest": handset.FIT[0], "thinnest": handset.THIN[0]}


def tool_of(clip):
    return "zibbo" if "zibbo" in clip else "surv" if "surv" in clip else None


class Crickent:
    """The disposable as the grip fitter sees it (Tools.crickent_part: CigaretteArt's body, hood, nozzle, wheel, lever)."""

    def __init__(self, art):
        import style_tools
        v, t = style_tools.Tools.crickent_part(style_tools.Tools, (np.zeros(3), np.array([0.0, 0.0, 0.0, 1.0])))
        self.items = [{"v": v, "t": t}]

    def posed(self, tool, state):
        return self.items


class Shim:
    """What contact.Checker asks of a style: when the cigarette is in no hand (from the clip's own events)."""

    def __init__(self):
        self.lips_window = {}


def parse_timeline(spec):
    tl = timeline.Timeline()
    for part in spec.split("|"):
        k, _, v = part.partition("=")
        if k.startswith(("grip", "pgrip")) or k == "Match.drop" or not v:
            continue
        p, ch = k.split(".")
        for kv in v.split(","):
            a, b = kv.split(":")
            tl.key(p, ch, float(a), float(b))
    return tl


def alone_windows(tree, length):
    ev = sorted((e["time"], e["intParameter"]) for e in tree["m_Events"] if e["functionName"] == "SmokerLips")
    out, start = [], None
    for t, v in ev:
        if v and start is None:
            start = t
        elif not v and start is not None:
            out.append((start - 1e-4, t - 1e-4))
            start = None
    if start is not None:
        out.append((start - 1e-4, length + 1))
    return out


def load_clip(spt, bundle, clip):
    import UnityPy
    rest, parent = rigfk.load_rig(spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    env = UnityPy.load(bundle)
    objs = {o.read_typetree()["m_Name"]: o for o in env.objects if o.type.name == "AnimationClip"}
    st = objs["smoker_smoke_1"].read_typetree()
    rig = choreo.Rig(rest, parent, rigfk.Pose(rest, parent, cliplib.channels(st, paths), cliplib.decode(st)[1].copy()), 0)
    tree = objs[clip].read_typetree()
    return rig, tree, cliplib.decode(tree)[1], cliplib.channels(tree, paths)


def checker(spt, art, clip, rig, tree, values, chans, rel):
    from author import BASE
    scene = lab.Scene(spt, BASE, rig, chans)
    tl = timeline.Timeline()
    for e in tree["m_Events"]:
        if e["functionName"] == "SmokerTimeline":
            tl = parse_timeline(e["data"])
    if tool_of(clip):
        with open(os.path.join(art, "tools.json")) as fh:
            gt = gameview.GameTools(art, json.load(fh))
    else:
        gt = Crickent(art)
    shim = Shim()
    shim.lips_window[clip] = alone_windows(tree, (len(values) - 1) * DT)
    return contact.Checker(scene, rig, shim, gt, handset.load(spt, [rel])[0]), tl, shim.lips_window[clip]


def job(args):
    spt, bundle, art, clip, label, rel = args
    rig, tree, values, chans = load_clip(spt, bundle, clip)
    idx = {(p, a): ix for p, a, ix in chans}
    ck, tl, wins = checker(spt, art, clip, rig, tree, values, chans, rel)
    return clip, label, measure(ck, tl, wins, clip, values, idx)


def arm_sides(hm):
    """'L' / 'R' per vertex, the sleeves included (the vertex's dominant bone)."""
    dom = hm.mesh.bones[np.arange(len(hm.mesh.verts)), np.argmax(hm.mesh.weights, axis=1)]
    names = [hm.mesh.bone_names[i] for i in dom]
    return np.array(["L" if "HumanL" in n else "R" if "HumanR" in n else "-" for n in names])


def inside(P, V, tri, direction):
    """Which points are inside the surface: signed crossings of a ray along `direction` (away from the mesh's open end)."""
    z = direction / np.linalg.norm(direction)
    x = np.cross(z, [0.31, 0.95, 0.0])
    x /= np.linalg.norm(x)
    Q, W = P @ np.stack([x, np.cross(z, x), z], 1), V @ np.stack([x, np.cross(z, x), z], 1)
    A, B, C = W[tri[:, 0]], W[tri[:, 1]], W[tri[:, 2]]
    lo, hi = np.minimum(np.minimum(A, B), C), np.maximum(np.maximum(A, B), C)
    out = np.zeros(len(P), bool)
    for i, q in enumerate(Q):
        m = np.nonzero((lo[:, 0] <= q[0]) & (hi[:, 0] >= q[0]) & (lo[:, 1] <= q[1]) & (hi[:, 1] >= q[1]) & (hi[:, 2] >= q[2]))[0]
        if not len(m):
            continue
        a, b, c = A[m], B[m], C[m]
        cr = lambda u, v: (v[:, 0] - u[:, 0]) * (q[1] - u[:, 1]) - (v[:, 1] - u[:, 1]) * (q[0] - u[:, 0])
        e0, e1, e2 = cr(a, b), cr(b, c), cr(c, a)
        area = e0 + e1 + e2
        hit = ((e0 >= 0) & (e1 >= 0) & (e2 >= 0)) | ((e0 < 0) & (e1 < 0) & (e2 < 0))
        zz = (e1 * a[:, 2] + e2 * b[:, 2] + e0 * c[:, 2]) / np.where(np.abs(area) < 1e-18, 1e-18, area)
        hit &= zz > q[2]
        out[i] = abs(int(np.sign(area[hit]).sum())) > 0
    return out


def hands_crossing(V, hm, sides, labels):
    """(depth m, what): glove vertices truly inside the other arm (signed ray crossings against its whole mesh, sleeve
    included).
    contact.Checker's quick test (behind the nearest vertex's normal) also fires beside the open edge of a palm patch: up to
    19 mm on one glove and 0 on the next for the same hands."""
    worst = (0.0, "")
    ts = sides[hm.tris]
    for a, b in (("L", "R"), ("R", "L")):
        tri = hm.tris[(ts == b).all(1)]
        pts = np.nonzero((sides == a) & (labels != "arm"))[0]
        bv = V[np.unique(tri)]
        hand_b = V[(sides == b) & (labels != "arm")]
        pts = pts[contact.near(V[pts], hand_b.min(0), hand_b.max(0), 0.02)]
        if not len(pts) or not len(bv):
            continue
        ins = pts[inside(V[pts], V, tri, hand_b.mean(0) - V[(sides == b) & (labels == "arm")].mean(0))]
        if len(ins):
            d = cKDTree(bv).query(V[ins])[0]          # (the meshes are dense: the nearest vertex is within ~1 mm of the surface)
            k = int(np.argmax(d))
            if d[k] > worst[0]:
                j = np.argmin(np.where((sides == b), np.linalg.norm(V - V[ins[k]], axis=1), 9.0))
                worst = (float(d[k]), f"{labels[ins[k]]} in {b}{labels[j].lstrip('LR')}")
    return worst


def measure(ck, tl, wins, clip, values, idx, frames=None):
    """The report lines for a clip's curves (all frames, or the given ones)."""
    act = idx[(build.FLAG_PATHS["cigarette"], "active")][0]
    series = {k: [] for k in ("hand_in_tool", "tool_in_hand", "hands", "alone", "press", "held")}
    flights, prev = {}, None
    sides = arm_sides(ck.hand)
    for f in frames if frames is not None else range(len(values)):
        t = f * DT
        r = ck.frame(clip, tool_of(clip) or "crickent", values, f, tl, idx)
        if r["hands"][0] > 0.001:
            r["hands"] = hands_crossing(r["verts"], ck.hand, sides, np.asarray(ck.labels))
        for k in ("hand_in_tool", "tool_in_hand", "hands"):
            series[k].append((t, r[k][0] * 1000, r[k][1]))
        if values[f, act] <= 0.5:
            prev = None
            continue
        cg = contact.cigarette_gaps(r["verts"], r["props"]["cigarette"], ck.labels)
        cg = {k: v for k, v in cg.items() if k != "arm"}
        near = min(cg, key=cg.get) if cg else "-"
        win = next((w for w in wins if w[0] <= t < w[1]), None)
        mid = r["props"]["cigarette"][0]
        if win is not None:
            series["alone"].append((t, max(0.0, -cg.get(near, 1.0)) * 1000, near))
            if prev is not None and np.linalg.norm(mid - prev) > 0.004:
                flights.setdefault(round(win[0], 2), []).append(f"{t:.2f}:{cg.get(near, 1.0) * 1000:.1f}({near})")
        else:
            right = {k: v for k, v in cg.items() if k.startswith("R")}
            if right:
                k = min(right, key=right.get)
                series["press"].append((t, max(0.0, -right[k]) * 1000, k))
            fingers = {grip_audit.finger_of(k) for k, v in right.items() if v * 1000 < TOUCH_MM} - {None}
            series["held"].append((t, len(fingers), ""))
            left = {k: v for k, v in cg.items() if k.startswith("L")}
            if left:
                k = min(left, key=left.get)
                series["alone"].append((t, max(0.0, -left[k]) * 1000, k))
        prev = mid
    out = []
    for k in ("hand_in_tool", "tool_in_hand", "hands", "alone", "press"):
        s = series[k]
        if not s:
            continue
        w = max(s, key=lambda x: x[1])
        lim = PRESS_MM if k == "press" else PEN_MM
        bad = [(x[0], x[1], x[2]) for x in s if x[1] > lim]
        line = f"{k} {w[1]:.1f} mm at {w[0]:.2f} ({w[2]})"
        if bad:
            line += f"; {len(bad)} frames over {lim}: {contact.spans([round(b[0], 2) for b in bad])} " + ", ".join(
                sorted({b[2] for b in bad})[:8])
        out.append(line)
    floats = [round(x[0], 2) for x in series["held"] if x[1] < 2]
    out.append(f"held {len(series['held'])} frames, floating {len(floats)} {contact.spans(floats) if floats else ''}")
    out += [f"air from {w}: " + " ".join(rows) for w, rows in flights.items()]
    return out


def main():
    ap = argparse.ArgumentParser()
    for a in ("--spt", "--bundle", "--art", "--out"):
        ap.add_argument(a, required=True)
    ap.add_argument("--only")
    ap.add_argument("--gloves")
    ap.add_argument("--jobs", type=int, default=10)
    args = ap.parse_args()
    clips = args.only.split(",") if args.only else CLIPS
    gloves = args.gloves.split(",") if args.gloves else list(GLOVES)
    jobs = [(args.spt, args.bundle, args.art, c, g, GLOVES[g]) for c in clips for g in gloves]
    res = {}
    with mp.Pool(min(args.jobs, len(jobs))) as pool:
        for clip, label, out in pool.imap_unordered(job, jobs):
            res[(clip, label)] = out
            print(f"{clip} [{label}] done ({len(res)}/{len(jobs)})", flush=True)
            with open(args.out, "w") as fh:
                for c in clips:
                    for g in gloves:
                        if (c, g) in res:
                            fh.write(f"{c} [{g}]\n" + "".join(f"   {x}\n" for x in res[(c, g)]))


if __name__ == "__main__":
    main()
