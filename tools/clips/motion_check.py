"""How natural the hands MOVE, over every built clip of a bundle (cigar_check / frame_check look at still frames):

    python -I tools/clips/motion_check.py --spt H:/SPT4.1.X --bundle unity/Build/smoker.bundle --out FILE.json [--only text]

In camera space, for each palm, fingertip and the held things, only while in the view:
  snap    a frame off the smooth path through its neighbours (cubic through 2 + 2), mm: a glitch or a hard stop
  still   the hand dead still (no point of it over 1.5 mm/s) for over 0.35 s, s
  spin    the fastest finger joint, deg/s
  fold    the wrist's fold as drawn, deg
"""
import argparse
import json
import multiprocessing as mp
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build  # noqa: E402
import choreo  # noqa: E402
import cliplib  # noqa: E402
import preview  # noqa: E402
import rigfk  # noqa: E402

RATE = build.RATE
W = {}
ASPECT, VFOV = 3440 / 1440, preview.FOV


def init(spt):
    W["rest"], W["parent"] = rigfk.load_rig(spt)
    W["paths"] = rigfk.crc_paths(W["rest"], extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])


def in_view(p):
    z = np.maximum(p[:, 2], 1e-4)
    t = np.tan(np.radians(VFOV / 2)) * 1.05
    return (p[:, 2] > 0.02) & (np.abs(p[:, 1] / z) < t) & (np.abs(p[:, 0] / z) < t * ASPECT)


def off_path(p):
    """Each frame's distance from the cubic through the two frames before and after it."""
    e = np.zeros(len(p))
    if len(p) > 4:
        e[2:-2] = np.linalg.norm(p[2:-2] - (-p[:-4] + 4 * p[1:-3] + 4 * p[3:-1] - p[4:]) / 6, axis=1)
    return e


def measure(args):
    name, tree = args
    rest, parent = W["rest"], W["parent"]
    values, chans = cliplib.decode(tree)[1], cliplib.channels(tree, W["paths"])
    pose = rigfk.Pose(rest, parent, chans, values)
    n = len(values)
    find = lambda b: rigfk.find(rest, b)
    pts, quats = {}, {}
    cam = find("Camera_animated")
    for s in "RL":
        pts[s + " palm"] = find(f"Base Human{s}Palm")
        for d in range(1, 6):
            pts[f"{s} f{d}"] = find(f"Base Human{s}Digit{d}3")
            for j in (1, 2, 3):
                quats[f"{s} f{d}{j}"] = find(f"Base Human{s}Digit{d}{j}")
    fore = {s: (find(f"Base Human{s}Forearm1"), find(f"Base Human{s}Palm"), find(f"Base Human{s}Digit31")) for s in "RL"}
    P = {k: np.zeros((n, 3)) for k in pts}
    Q = {k: np.zeros((n, 4)) for k in quats}
    fold = {s: np.zeros(n) for s in "RL"}
    for f in range(n):
        cache = {}
        T, R, _ = pose.world(f, cam, cache)
        cp, ax = preview.camera_from(T, R)
        see = lambda p: ax.T @ (np.asarray(pose.world(f, p, cache)[0]) * choreo.SQ - cp)
        for k, p in pts.items():
            P[k][f] = see(p)
        for k, p in quats.items():
            Q[k][f] = pose.local(f, p)[1]
        for s, (a, b, c) in fore.items():
            a, b, c = see(a), see(b), see(c)
            u, v = b - a, c - b
            fold[s][f] = np.degrees(np.arccos(np.clip(u @ v / np.linalg.norm(u) / np.linalg.norm(v), -1, 1)))
    rows, h = [], 1.0 / RATE
    for s in "RL":
        mine = [k for k in pts if k[0] == s]
        seen = {k: in_view(P[k]) for k in mine}
        any_seen = np.any([seen[k] for k in mine], axis=0)
        for k in mine:
            e = off_path(P[k]) * 1000 * seen[k]
            for f in np.nonzero(e > 2.5)[0]:
                if e[f] == e[max(0, f - 2):f + 3].max():
                    rows.append(("snap", k, round(f * h, 2), round(float(e[f]), 1)))
        sp = np.max([np.r_[0, np.linalg.norm(np.diff(P[k], axis=0), axis=1)] * RATE * 1000 for k in mine], axis=0)
        run = 0
        for f in range(n + 1):
            if f < n and any_seen[f] and sp[f] < 1.5:
                run += 1
                continue
            if run * h > 0.35:
                rows.append(("still", s, round((f - run) * h, 2), round(run * h, 2)))
            run = 0
        for k in [k for k in quats if k[0] == s]:
            q = Q[k] / np.linalg.norm(Q[k], axis=1, keepdims=True)
            w = np.r_[0, 2 * np.degrees(np.arccos(np.clip(np.abs(np.sum(q[1:] * q[:-1], axis=1)), 0, 1)))] * RATE * any_seen
            f = int(w.argmax())
            if w[f] > 900:
                rows.append(("spin", k, round(f * h, 2), round(float(w[f]))))
        v = fold[s] * seen[s + " palm"]
        bad = np.nonzero(v > 50)[0]
        if len(bad):
            f = int(v.argmax())
            rows.append(("fold", s, round(f * h, 2), round(float(v[f])), round(len(bad) * h, 1)))
    return name, round((n - 1) * h, 2), rows


def main():
    import UnityPy
    ap = argparse.ArgumentParser()
    for a in ("--spt", "--bundle", "--out"):
        ap.add_argument(a, required=True)
    ap.add_argument("--only", default="")
    ap.add_argument("--jobs", type=int, default=10)
    args = ap.parse_args()
    trees = {}
    for o in UnityPy.load(args.bundle).objects:
        if o.type.name == "AnimationClip":
            t = o.read_typetree()
            if args.only in t["m_Name"]:
                trees[t["m_Name"]] = t
    out = {}
    with mp.Pool(args.jobs, init, (args.spt,)) as pool:
        for name, length, rows in pool.imap_unordered(measure, sorted(trees.items(), key=lambda kv: -kv[1]["m_MuscleClip"]["m_StopTime"])):
            out[name] = {"length": length, "rows": rows}
    with open(args.out, "w") as fh:
        json.dump(out, fh)
    kinds = {k: sum(1 for c in out.values() for r in c["rows"] if r[0] == k) for k in ("snap", "still", "spin", "fold")}
    print(f"{len(out)} clips:", kinds)


if __name__ == "__main__":
    main()
