"""The cigars' built clips (author_cigar.py's WORK/<box>.pkl) through the game's camera, with the box, the cigar and the lighter:

    python tools/art/cigar_sheet.py --spt H:/SPT4.1.X --cigars .work/cigars --work .work/clips --box gavan --clip start --from 0 --to 5 --step 0.25 --out sheet.png

--gif writes the span as an animation too. Shading is raster.py's, not the game's.
"""
import argparse
import os
import pickle
import sys
from concurrent.futures import ProcessPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [os.path.join(HERE, "..", "clips"), HERE]
import numpy as np  # noqa: E402
import cigar_hands as ch  # noqa: E402
import preview as pv  # noqa: E402
import raster  # noqa: E402

W = {}


def tool_of(name):
    """The lighter a light-up is played with, None: the disposable (cigar_tools.py)."""
    return next((t for t in ("zibbo", "surv") if f"_{t}" in name), None)


def load(spt, cigars, work, box, clip, size, fov, view, tools=None):
    import author_cigar
    rest, parent, chans, _, rig = author_cigar.rig_of(spt)
    with open(os.path.join(work, box + ".pkl"), "rb") as fh:
        D = pickle.load(fh)
    name = clip_name(D["clips"], clip)
    base, values, events = D["clips"][name]
    W.update(D, slot=D["slots"].get(name), lid=D["lids"].get(name), rig=rig, rest=rest, parent=parent, chans=chans[base], values=values, events=events, name=name, set=ch.Set(cigars),
             hands=pv.load_hands(spt, "hands_bear_tactical_long"), parts=[p for p in pv.load_props(spt) if p[0] != "cigarette"],
             idx={(p, a): ix for p, a, ix in chans[base]}, size=size, fov=fov, view=view)
    W["tool"] = tool_of(name)
    if W["tool"]:
        import json
        import gameview
        import timeline
        if not tools:
            sys.exit(f"{name}: --tools FOLDER (tools/art/gameart.py's) draws its lighter")
        with open(os.path.join(tools, "tools.json")) as fh:
            W["gt"] = gameview.GameTools(tools, json.load(fh))
        W["tl"] = timeline.parse(next(e[2] for e in events if e[1] == "SmokerTimeline"))
        W["parts"] = [p for p in W["parts"] if p[0] != "lighter"]
    pv.CIG_ANCHOR = W["set"].J["cigars"][D["cigar"]].get("grip", ch.grip(D["cigar"]))


def clip_name(clips, clip):
    """start / start_low / start_gold / start_low_gold / smoke / drop / lower: this box's one."""
    part, _, more = clip.partition("_")
    return next(n for n in clips if n in (f"smoker_cigar_{part}{box}{'_' + more if more else ''}" for box in ("", "_dozor", "_port")))


def others(b, slot):
    """The slots filled round the one taken (CigarBoxDesign.KeepOrder), as full as that clip's box can be."""
    return [i for i in range(len(b["slots"])) if i != slot and i // b["columns"] <= slot // b["columns"]]


def tool_parts(pose, f):
    """[(vertices in the root's frame, triangles, colour)] of the Zibbo or SurvL at frame f, its lid and wheel as the clip's timeline has them."""
    import choreo
    T, R, _ = pose.world(f, choreo.LIGHTER_CARRIER)
    state = {f"{p}.{c}": W["tl"].at(p, c, f / 30) for p, c in W["tl"].channels if p in ("Lid", "Wheel", "Cap", "Lever")}
    tint = ((0.72, 0.72, 0.75), (0.45, 0.42, 0.40), (0.62, 0.64, 0.70), (0.80, 0.62, 0.30))
    return [(it["v"] @ pv.q2m(R).T + T, it["t"], tint[i % 4]) for i, it in enumerate(W["gt"].posed(W["tool"], state))]


def lid_at(keys, t):
    ks = sorted(keys)
    if t <= ks[0][0]:
        return ks[0][1]
    for (t0, v0), (t1, v1) in zip(ks, ks[1:]):
        if t <= t1:
            u = (t - t0) / max(t1 - t0, 1e-6)
            return v0 + (v1 - v0) * u * u * (3 - 2 * u)
    return ks[-1][1]


def frame(t):
    import build
    import choreo
    import rigfk
    import style_classic
    f = min(int(round(t * 30)), len(W["values"]) - 1)
    on = {k: W["values"][f, W["idx"][(p, "active")][0]] > 0.5 for k, p in build.FLAG_PATHS.items()}
    pose, items = pv.frame_items(W["values"], W["chans"], W["rest"], W["parent"], f, W["hands"], W["parts"],
                                 lambda o, _: o != "flame" and on.get(o, False))
    eye, axes = pv.camera(pose, f, W["rest"])
    out = [dict(v=(v * pv.SQUASH - eye) @ axes, t=tri, color=col) for v, tri, col in items]
    s, cut = W["set"], next((e[0] for e in W["events"] if e[1] == "SmokerCut"), 0.0)

    def put(parts, R, T):
        for p in parts:
            p["v"] = ((p["v"] @ R.T + T) * pv.SQUASH - eye) @ axes
            n = (p["n"] @ R.T / pv.SQUASH) @ axes
            p["n"] = n / np.linalg.norm(n, axis=1, keepdims=True)
            out.append(p)
    if on["cigarette"]:
        T, R, _ = pose.world(f, choreo.CIG_CARRIER)
        parts = s.cigar(W["cigar"], np.eye(3), np.zeros(3), "_cut" if t >= cut else "")
        for p in parts:
            p["v"] = pv.cig_local(R, p["v"])
        put(parts, pv.q2m(R), T)
    if W["tool"] and on["lighter"]:
        out += [dict(v=(v * pv.SQUASH - eye) @ axes, t=tri, color=np.tile(col, (len(tri), 1))) for v, tri, col in tool_parts(pose, f)]
    if on["flame"]:                         # the gas flame's size (FlameFx.cs), its foot at the nozzle
        T, R, _ = pose.world(f, choreo.LIGHTER_CARRIER)
        tall = {"zibbo": 0.034, "surv": 0.026}.get(W["tool"], 0.024)
        nozzle = W["gt"].G["ZibboWick" if W["tool"] == "zibbo" else "SurvJet"] if W["tool"] else style_classic.NOZZLE
        root, up = T + rigfk.qrot(R, np.asarray(nozzle, float)), W["rig"].dir_to_root(np.array([0.0, 1.0, 0.0]))
        a = np.cross(up, W["rig"].dir_to_root(np.array([0.0, 0.0, 1.0])))
        b, n = np.cross(up, a), 10
        rows = [(0.0, 0.0018), (0.25 * tall, 0.0042), (0.5 * tall, 0.0036), (tall, 0.0002)]
        ring = [np.cos(2 * np.pi * i / n) * a + np.sin(2 * np.pi * i / n) * b for i in range(n)]
        v = np.array([root + up * h + r * q for h, r in rows for q in ring])
        tri = np.array([t_ for j in range(len(rows) - 1) for i in range(n) for k in [(i + 1) % n]
                        for t_ in ((j * n + i, j * n + k, j * n + n + i), (j * n + k, j * n + n + k, j * n + n + i))])
        out.append(dict(v=(v * pv.SQUASH - eye) @ axes, t=tri, color=np.tile((1.0, 0.8, 0.15), (len(tri), 1))))
    gone = 5.40
    if "start" in W["name"] and t < gone:
        m = next(p for p in W["rest"] if p.endswith("weapon_L_IK_marker"))
        palm = next(p for p in W["rest"] if p.endswith("Base HumanLPalm"))
        T, R, _ = pose.world(f, palm)
        pos, rot = choreo.attach(None, T, R, np.array(W["grip"][:3]), np.array(W["grip"][3:]))
        put(s.box(W["box"], np.eye(3), np.zeros(3), lid_at(W["lid"], t), 0), pv.q2m(rot), pos)
        b = s.J["boxes"][W["box"]]
        for i in others(b, W["slot"]):
            put(s.cigar(b["cigar"], ch.rz(b["rolls"][i]), np.array(b["slots"][i]), "_box"), pv.q2m(rot), pos)
    v = W["view"]
    if v:
        at = np.array(v[3:6])
        cam = np.array(v[:3])
        return raster.render(out, cam, raster.look(cam, at), size=W["size"], fov=W["fov"], label=f"{t:.2f}")
    return raster.render(out, np.zeros(3), np.eye(3), size=W["size"], fov=W["fov"], label=f"{t:.2f}")


def main():
    ap = argparse.ArgumentParser()
    for a in ("--spt", "--cigars", "--work", "--box", "--clip", "--out"):
        ap.add_argument(a, required=True)
    ap.add_argument("--from", dest="a", type=float, default=0.0)
    ap.add_argument("--to", dest="b", type=float, default=1.0)
    ap.add_argument("--step", type=float, default=0.25)
    ap.add_argument("--at", help="these times instead (comma-separated)")
    ap.add_argument("--cols", type=int, default=5)
    ap.add_argument("--size", default="516x290")
    ap.add_argument("--fov", type=float, default=pv.FOV)
    ap.add_argument("--view", help="another eye: ex,ey,ez,tx,ty,tz in the camera's space")
    ap.add_argument("--gif")
    ap.add_argument("--tools", help="tools/art/gameart.py's folder: the Zibbo's and the SurvL's models")
    ap.add_argument("--jobs", type=int, default=6)
    args = ap.parse_args()
    ts = [float(x) for x in args.at.split(",")] if args.at else list(np.arange(args.a, args.b + 1e-6, args.step))
    size = tuple(int(x) for x in args.size.split("x"))
    view = [float(x) for x in args.view.split(",")] if args.view else None
    with ProcessPoolExecutor(min(args.jobs, len(ts)), initializer=load, initargs=(args.spt, args.cigars, args.work, args.box, args.clip, size, args.fov, view, args.tools)) as ex:
        ims = list(ex.map(frame, ts))
    raster.sheet(ims, args.cols).save(args.out)
    if args.gif:
        raster.gif(ims, args.gif, fps=1.0 / args.step)


if __name__ == "__main__":
    main()
