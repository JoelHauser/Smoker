"""Only the three smoking clips (V, pinch, cupped), built from source in a minute, and put in a bundle in place of its own:

    python -I tools/clips/smoke_clips.py --spt H:/SPT4.1.X --art ART --grip v --emit FILE.npz          (once per grip, side by side)
    python -I tools/clips/smoke_clips.py --spt H:/SPT4.1.X --bundle IN --compare a.npz,b.npz,c.npz      how far each is from IN's
    python -I tools/clips/smoke_clips.py --spt H:/SPT4.1.X --bundle IN --put a.npz,b.npz,c.npz --out OUT

Every other clip keeps its bytes. The same curves author.py builds: with the source of a bundle, --compare says 0 for it."""
import argparse
import os
import sys

import numpy as np
import UnityPy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import author  # noqa: E402
import build  # noqa: E402
import choreo  # noqa: E402
import cliplib  # noqa: E402
import rigfk  # noqa: E402

CLIPS = {"v": "smoker_smoke_1", "pinch": "smoker_smoke_pinch", "cupped": "smoker_smoke_cupped"}


def make(args):
    import grasp
    import handset
    import lab
    import style_tools
    rest, parent = rigfk.load_rig(args.spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    trees = {t["m_Name"]: t for t in (o.read_typetree() for o in UnityPy.load(author.BASE).objects if o.type.name == "AnimationClip")}
    chans = {n: cliplib.channels(t, paths) for n, t in trees.items()}
    dec = {n: cliplib.decode(trees[n]) for n in ("smoker_smoke_1", "smoker_start")}
    base = "smoker_smoke_1"
    rig = choreo.Rig(rest, parent, rigfk.Pose(rest, parent, chans[base], dec[base][1].copy()), 0)
    scene = lab.Scene(args.spt, author.BASE, rig, chans["smoker_start"])
    grasp.CACHE = os.path.join(args.art, "fitcache")
    st = style_tools.Tools(rig, args.art, None)
    st.set_entry(rigfk.Pose(rest, parent, chans["smoker_start"], dec["smoker_start"][1]))
    st.probe = grasp.Probe(scene, rig, chans["smoker_start"], build.base_row(rig, chans["smoker_start"]), handset.load(args.spt, handset.FIT + [handset.DEFAULT]))
    st.using(args.grip)
    lib = st.smoke_library() if args.grip == "v" else st.grip_library(args.grip)
    st.using(args.grip)
    values, reports, events = build.build_clip(rig, st, chans[base], dec[base][1], st.rolled(lib, args.grip), None)
    ev = [author.event(*e) for e in sorted(events, key=lambda e: e[0])]
    between = build.between_keys(rig, chans[base], values)
    if between["min |q|"] < 0.9:
        sys.exit(f"a rotation curve passes |q| {between['min |q|']} between keys: the bone spins there")
    np.savez(args.emit, values=values, events=np.array(ev, dtype=object), clip=CLIPS[args.grip])
    wr = np.array([r[1]["R"]["wrist"] for r in reports])
    print(f"{CLIPS[args.grip]}: {len(values)} frames, between keys {between}, R wrist flex {wr[:, 0].min():.0f}..{wr[:, 0].max():.0f}, "
          f"deviation {wr[:, 1].min():.0f}..{wr[:, 1].max():.0f}, twist {wr[:, 2].min():.0f}..{wr[:, 2].max():.0f}, "
          f"overreach {sum(r[1]['R']['overreach'] for r in reports)}")


def signed(values, old, chans):
    """Each rotation curve with the sign the bundle's own clip starts with (q and -q are the same turn)."""
    values = values.copy()
    for p, a, ix in chans:
        if a == 2 and np.dot(values[0, ix], old[0, ix]) < 0:
            values[:, ix] *= -1
    return values


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    for a in ("--art", "--grip", "--emit", "--bundle", "--compare", "--put", "--out"):
        ap.add_argument(a)
    args = ap.parse_args()
    if args.emit:
        return make(args)
    rest, _ = rigfk.load_rig(args.spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    env = UnityPy.load(args.bundle)
    objs = {o.read_typetree()["m_Name"]: o for o in env.objects if o.type.name == "AnimationClip"}
    new = {}
    for f in (args.compare or args.put).split(","):
        with np.load(f, allow_pickle=True) as z:
            name, tree = str(z["clip"]), objs[str(z["clip"])].read_typetree()
            old, chans = cliplib.decode(tree)[1], cliplib.channels(tree, paths)
            values, events = signed(z["values"], old, chans), list(z["events"])
        same = values.shape == old.shape
        print(f"{name}: frames {len(old)} -> {len(values)}, most a curve differs {np.abs(values - old).max() if same else float('nan'):.2e}, "
              f"events {'as before' if [(round(e['time'], 3), e['functionName'], e['data'], e['intParameter']) for e in events] == [(round(e['time'], 3), e['functionName'], e['data'], e['intParameter']) for e in tree['m_Events']] else 'CHANGED'}")
        new[name] = (tree, values, events, chans)
    if args.compare:
        return
    for name, (tree, values, events, chans) in new.items():
        cliplib.encode(tree, values, events=events, stepped=[ix[0] for p, a, ix in chans if a == "active"])
        objs[name].save_typetree(tree)
    data = env.file.save(packer="original")
    with open(args.out, "wb") as fh:
        fh.write(data)
    for o in UnityPy.load(args.out).objects:
        if o.type.name == "AnimationClip" and o.read_typetree()["m_Name"] in new:
            t = o.read_typetree()
            print(f"  wrote {t['m_Name']}: read-back error {np.abs(cliplib.decode(t)[1] - new[t['m_Name']][1]).max():.1e}")


if __name__ == "__main__":
    main()
