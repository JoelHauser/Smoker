"""How deep the gloves go into the cigar, the box, its lid and each other over the cigars' built clips (author_cigar.py's WORK/<box>.pkl):

    python tools/art/cigar_check.py --spt H:/SPT4.1.X --cigars .work/cigars --work .work/clips [--every N]

Skin presses 1-2 mm where it holds something; anything past LIMIT is listed with its times.
"""
import argparse
import os
import sys
from concurrent.futures import ProcessPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "clips"), HERE]
import numpy as np  # noqa: E402
import cigar_sheet as cs  # noqa: E402

LIMIT = 3.0             # mm
CLIPS = ("start", "smoke", "drop", "lower", "release")


def init(spt, cigars, work, box, clip, tools=None):
    cs.load(spt, cigars, work, box, clip, (8, 8), 50, None, tools)
    h = cs.W["hands"]
    lab = np.array(h.bone_names)[h.bones[np.arange(len(h.verts)), h.weights.argmax(1)]]
    cs.W["label"] = np.array([n[10:] if n.startswith("Base Human") else n for n in lab])
    cs.W["side"] = np.array(["L" if n.startswith("LDigit") or n == "LPalm" else "R" if n.startswith("RDigit") or n == "RPalm" else "-" for n in cs.W["label"]])


def frame(f):
    import build
    import choreo
    import contact
    pv, W = cs.pv, cs.W
    pose, items = pv.frame_items(W["values"], W["chans"], W["rest"], W["parent"], f, W["hands"], [], lambda o, _: False)
    v, t = items[0][0], items[0][1]
    side, lab, out = W["side"], W["label"], []
    J = W["set"].J
    c = J["cigars"][W["cigar"]]

    def worst(name, depth, who):
        if len(depth):
            j = int(np.argmax(depth))
            if depth[j] > 0:
                out.append((name, float(depth[j]) * 1000, who[j], f / 30))
    if W["values"][f, W["idx"][(build.FLAG_PATHS["cigarette"], "active")][0]] > 0.5:
        T, R, _ = pose.world(f, choreo.CIG_CARRIER)
        q = pv.cig_unlocal(R, (v - T) @ pv.q2m(R))
        r = np.hypot(q[:, 0], q[:, 1])
        d = np.minimum.reduce([c["radius"] - r, q[:, 2], c["length"] - q[:, 2]])
        for s in "LR":
            m = side == s
            worst(f"{s} hand in cigar", d[m], lab[m])
    if W["tool"] and W["values"][f, W["idx"][(build.FLAG_PATHS["lighter"], "active")][0]] > 0.5:
        lit = W["values"][f, W["idx"][(build.FLAG_PATHS["flame"], "active")][0]] > 0.5
        parts = cs.tool_parts(pose, f)
        for pv_, pt, _ in parts:
            for s in "LR":
                m = np.nonzero(side == s)[0]
                m = m[contact.near(v[m], pv_.min(0), pv_.max(0), 0.0)]
                m = m[contact.winding(v[m], pv_, pt) > 0.5] if len(m) else m
                if len(m):
                    worst(f"{s} hand in lighter{' (lit)' if lit else ''}", contact.point_tri_distance(v[m], *(pv_[pt[:, k]] for k in range(3))), lab[m])
        if W["values"][f, W["idx"][(build.FLAG_PATHS["cigarette"], "active")][0]] > 0.5:
            q = pv.cig_unlocal(R, (np.concatenate([p[0] for p in parts]) - T) @ pv.q2m(R))
            worst("lighter in cigar", np.minimum.reduce([c["radius"] - np.hypot(q[:, 0], q[:, 1]), q[:, 2], c["length"] - q[:, 2]]), ["-"] * len(q))
    if "start" in W["name"] and f / 30 < 5.24:
        palm = next(p for p in W["rest"] if p.endswith("Base HumanLPalm"))
        T, R, _ = pose.world(f, palm)
        pos, rot = choreo.attach(None, T, R, np.array(W["grip"][:3]), np.array(W["grip"][3:]))
        b = J["boxes"][W["box"]]
        w, h, l = b["size"]
        q = (v - pos) @ pv.q2m(rot)
        H = np.array(b["hinge"])
        lid = cs.lid_at(W["lid"], f / 30)
        body = np.minimum.reduce([w / 2 - np.abs(q[:, 0]), l / 2 - np.abs(q[:, 2]), H[1] - q[:, 1], q[:, 1]])
        # (the inside of an open box holds its round cigars, and nothing between and above them; the one being taken is "cigar")
        iw, il = b["inner"]
        inner = (np.abs(q[:, 0]) < iw / 2) & (np.abs(q[:, 2]) < il / 2)
        if lid > 1:
            row = [c["radius"] - np.hypot(q[:, 0] - x[0], q[:, 1] - x[1]) for x in (b["slots"][i] for i in cs.others(b, W["slot"]))]
            body = np.where(inner, np.minimum(body, np.maximum.reduce(row)), body)
        k = (q - H) @ cs.ch.rx(lid)
        lidd = np.minimum.reduce([w / 2 - np.abs(k[:, 0]), k[:, 2] + l, -k[:, 2], k[:, 1], (h - H[1]) - k[:, 1]])
        for s in "LR":
            m = side == s
            worst(f"{s} hand in box", body[m], lab[m])
            worst(f"{s} hand in lid", lidd[m], lab[m])
    n = contact.vertex_normals(v, t)
    a, b_ = np.nonzero(side == "L")[0], np.nonzero(side == "R")[0]
    near = a[contact.near(v[a], v[b_].min(0), v[b_].max(0), 0.0)]
    if len(near):
        worst("L hand in R hand", contact.inside_surface(v[near], v[b_], n[b_], max_d=0.01), lab[near])
    return out


def main():
    import contact
    ap = argparse.ArgumentParser()
    for a in ("--spt", "--cigars", "--work"):
        ap.add_argument(a, required=True)
    ap.add_argument("--every", type=int, default=1)
    ap.add_argument("--jobs", type=int, default=8)
    ap.add_argument("--box", default="gavan,dozor,port")
    ap.add_argument("--tools", help="tools/art/gameart.py's folder: checks the light-ups with the Zibbo and the SurvL too")
    ap.add_argument("--only", help="these clips only (start_zibbo,start_low_surv_gold...)")
    args = ap.parse_args()
    import pickle
    for box in args.box.split(","):
        with open(os.path.join(args.work, box + ".pkl"), "rb") as fh:
            D = pickle.load(fh)["clips"]
        own = {"gavan": "start", "dozor": "start_dozor", "port": "start_port"}[box]
        for clip in (("start",) if box == "port" else CLIPS) + tuple("start" + x for x in ("_gold", "_low", "_low_gold") if any(k.endswith(own + x) for k in D)) \
                + (tuple(f"start{low}_{t}{g}" for low in ("", "_low") for t in ("zibbo", "surv") for g in ("", "_gold") if any(k.endswith(f"{own}{low}_{t}{g}") for k in D)) if args.tools else ()):
            if args.only and clip not in args.only.split(","):
                continue
            n = len(D[cs.clip_name(D, clip)][1])
            with ProcessPoolExecutor(args.jobs, initializer=init, initargs=(args.spt, args.cigars, args.work, box, clip, args.tools)) as ex:
                rows = [r for rs in ex.map(frame, range(0, n, args.every), chunksize=16) for r in rs]
            for what in sorted({r[0] for r in rows}):
                mine = [r for r in rows if r[0] == what]
                top = max(mine, key=lambda r: r[1])
                bad = [r[3] for r in mine if r[1] > LIMIT]
                print(f"{box} {clip}: {what} {top[1]:.1f} mm ({top[2]} at {top[3]:.2f} s){'; over ' + str(LIMIT) + ' mm at ' + contact.spans(bad, args.every / 30 + 0.02) if bad else ''}", flush=True)


if __name__ == "__main__":
    main()
