"""The cigars' clips (cigar.py) into a bundle of their own, unity/Build/smoker_cigars.bundle: the cigarettes' is not touched.

    python tools/clips/author_cigar.py --spt H:/SPT4.1.X --art ART --tools TOOLS --cigars .work/cigars --work .work/clips [--check]

Each box's clips are built in a process of their own (cigar.py sets the cigar's length for the whole process) and saved to
WORK/<box>.pkl (cigar_sheet.py draws from there); then they are written as one bundle. --check stops before the bundle.
--tools: a folder tools/art/gameart.py wrote (tools.json, game_*.obj): the light-ups with the Zibbo and the SurvL too (cigar_tools.py).
"""
import argparse
import hashlib
import os
import pickle
import subprocess
import sys

import numpy as np
import UnityPy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import author  # noqa: E402
import build  # noqa: E402
import bundle_clean  # noqa: E402
import choreo  # noqa: E402
import cigar_tools  # noqa: E402
import cliplib  # noqa: E402
import rigfk  # noqa: E402

OUT = os.path.join(author.REPO, "unity", "Build", "smoker_cigars.bundle")
CAB = "CAB-" + hashlib.md5(b"smoker_cigars.bundle").hexdigest()
COMFORT = (75, 40, 100)          # flex, deviation, twist (deg): author.py's


def rig_of(spt):
    rest, parent = rigfk.load_rig(spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    env = UnityPy.load(author.BASE)
    trees = {t["m_Name"]: t for t in (o.read_typetree() for o in env.objects if o.type.name == "AnimationClip")}
    decoded = {n: cliplib.decode(t) for n, t in trees.items()}
    chans = {n: cliplib.channels(t, paths) for n, t in trees.items()}
    ref = rigfk.Pose(rest, parent, chans["smoker_smoke_1"], decoded["smoker_smoke_1"][1].copy())
    return rest, parent, chans, decoded, choreo.Rig(rest, parent, ref, 0)


def worker(args):
    import cigar
    import grasp
    import handset
    import lab
    rest, parent, chans, decoded, rig = rig_of(args.spt)
    grasp.CACHE = os.path.join(args.art, "fitcache")
    st = cigar.Cigar.ready(rig, args.art, args.cigars, args.box, rigfk.Pose(rest, parent, chans["smoker_start"], decoded["smoker_start"][1]),
                           lambda: grasp.Probe(lab.Scene(args.spt, author.BASE, rig, chans["smoker_start"]), rig, chans["smoker_start"],
                                               build.base_row(rig, chans["smoker_start"]), handset.load(args.spt, handset.FIT + [handset.DEFAULT])), args.work)
    st.kits = cigar_tools.load(args.work, args.tools)
    plan = st.clips()
    print(f"lid choice {st.lid_choice}; toast {st.toast_choice}")
    for what in ("box", "lid", "shut", "grab", "pinch", "pose", "light", "smoke", "roll", "toss", "golden"):
        print(f"{what}: {getattr(st, what + '_report', None)}")
    for name, report in getattr(st, "lights_report", {}).items():
        print(f"with another lighter, {name}: {report}")
    out, ref = {}, None
    first = next(n for n in plan if "smoke" in n[len("smoker_"):])
    for name in [first] + [n for n in plan if n != first]:
        base, clip = plan[name]
        values, reports, events = build.build_clip(rig, st, chans[base], decoded[base][1], clip, ref)
        if ref is None:
            ref = {p: values[0, ix].copy() for p, a, ix in chans[base] if a == 2}
        # (build.py puts the handoff 0.1 s after the flame, when the fingers are only just opening: here first once they are open, for the weapon
        # up only (1), then once the lips have it where they hold it)
        late = cigar.GOLD if name.endswith("_gold") else 0.0
        off = [(at + late, "SmokerHandoff", "", up) for at, up in ((cigar.T_HANDOFF_UP, 1), (cigar.T_HANDOFF, 0))] if any(e[1] == "SmokerHandoff" for e in events) else []
        events = sorted([e for e in events if e[1] != "SmokerHandoff"] + off, key=lambda e: e[0])
        out[name] = (base, values, events)
        between = build.between_keys(rig, chans[base], values)
        print(f"{name}: {len(values)} frames; motion {build.check(rig, chans[base], values)}")
        print(f"   between keys {between}; events {[(round(e[0], 2), e[1]) + tuple(e[3:]) for e in events]}")
        if between["min |q|"] < 0.9:
            sys.exit(f"{name}: a rotation curve passes |q| {between['min |q|']} between keys: the bone spins there")
        for s in "LR":
            w = np.array([r[1][s]["wrist"] for r in reports])
            past = [r[0] for r, x in zip(reports, w) if any(abs(x[i]) > COMFORT[i] for i in range(3))]
            print(f"   {s} wrist flex {w[:, 0].min():.0f}..{w[:, 0].max():.0f}, deviation {w[:, 1].min():.0f}..{w[:, 1].max():.0f}, twist "
                  f"{w[:, 2].min():.0f}..{w[:, 2].max():.0f}; overreach {sum(r[1][s]['overreach'] for r in reports)} frames; past comfort "
                  f"{len(past)} frames {[round(p, 2) for p in past[::6]]}")
    join(rest, parent, chans, out, st)
    if args.box in cigar.SHARES:
        out = {n: c for n, c in out.items() if n.startswith("smoker_cigar_start" + cigar.SUFFIX[args.box])}
    with open(os.path.join(args.work, args.box + ".pkl"), "wb") as fh:
        pickle.dump({"clips": out, "table": st.table, "box": args.box, "cigar": st.cigar, "grip": np.concatenate(cigar.BOXES[args.box][0]).tolist(),
                     "slots": st.slots, "lids": {n: [(t, tl.at("PackLid", "rx", t)) for t in np.arange(0.0, tl.channels[("PackLid", "rx")][-1][0] + 0.02, 1 / 120)] for n, tl in st.timelines.items() if ("PackLid", "rx") in tl.channels}}, fh)


def join(rest, parent, chans, out, st):
    """Where one clip hands over to another with no blend: how far the markers and the cigar jump."""
    watch = [rigfk.find(rest, n) for n in ("weapon_R_IK_marker", "weapon_L_IK_marker", "Bend_Goal_Right", "Bend_Goal_Left")] + [choreo.CIG_CARRIER]

    def snap(name, f):
        base, values, _ = out[name]
        f %= len(values)
        pose = rigfk.Pose(rest, parent, chans[base], values[f:f + 1])
        return {p: pose.world(0, p) for p in watch}

    def gap(a, b):
        return (max(np.linalg.norm(a[p][0] - b[p][0]) * 100 for p in watch),
                max(np.degrees(2 * np.arccos(min(1.0, abs(float(np.dot(a[p][1], b[p][1])))))) for p in watch))
    # (a second box of the same cigars has light-ups only)
    names = {k: next((n for n in out if k in n and not n.endswith(("_low", "_gold") + cigar_tools.TOOLS)), None) for k in ("start", "cigar_smoke", "drop", "lower")}
    rest0 = snap(names["cigar_smoke"], 0)
    pairs = [("start -> smoke", snap(names["start"], -1), rest0)] + [(f"smoke -> {k}", rest0, snap(names[k], 0)) for k in ("drop", "lower") if names[k]]
    pairs += [(n[len("smoker_cigar_"):] + " -> smoke", snap(n, -1), rest0) for n in out if n.endswith(("_low", "_gold") + cigar_tools.TOOLS)]
    for n, k, a, b in st.table:
        if n != "pad":
            pairs += [(f"{n} start", snap(names["cigar_smoke"], round(a * 30)), rest0), (f"{n} end", snap(names["cigar_smoke"], round(b * 30) - 1), rest0)]
    worst = 0.0
    for label, a, b in pairs:
        cm, deg = gap(a, b)
        worst = max(worst, cm)
        if cm > 0.3 or deg > 3:
            print(f"   JOIN {label}: {cm:.2f} cm, {deg:.1f} deg")
    print(f"   joins: {len(pairs)}, worst {worst:.2f} cm")


def write(args, boxes):
    env = UnityPy.load(author.BASE)
    objs = {o.read_typetree()["m_Name"]: o for o in env.objects if o.type.name == "AnimationClip"}
    built = {}
    for b in boxes:
        with open(os.path.join(args.work, b + ".pkl"), "rb") as fh:
            built.update(pickle.load(fh)["clips"])
    author.clone_clips(env, objs, {n: base for n, (base, _, _) in built.items()})
    env = UnityPy.load(env.file.save(packer="original"))
    rest, _ = rigfk.load_rig(args.spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    clips = {}
    for o in env.objects:
        if o.type.name != "AnimationClip":
            continue
        tree = o.read_typetree()
        if tree["m_Name"] in built:
            _, values, events = built[tree["m_Name"]]
            stepped = [ix[0] for p, a, ix in cliplib.channels(tree, paths) if a == "active"]
            cliplib.encode(tree, values, events=[author.event(*e) for e in events], stepped=stepped)
            o.save_typetree(tree)
            clips[o.path_id] = tree["m_Name"]
    # these clips alone: the cigarettes', the materials and the shaders are in smoker.bundle
    sf = next(f for f in env.file.files.values() if hasattr(f, "objects"))
    bundle = next(o for o in env.objects if o.type.name == "AssetBundle")
    bt = bundle.read_typetree()
    order = sorted(clips.items(), key=lambda kv: kv[1])
    bt["m_PreloadTable"] = [{"m_FileID": 0, "m_PathID": i} for i, _ in order]
    bt["m_Container"] = [(f"assets/smoker/animations/{n}.anim", {"preloadIndex": k, "preloadSize": 1, "asset": {"m_FileID": 0, "m_PathID": i}})
                         for k, (i, n) in enumerate(order)]
    bt["m_Name"] = bt["m_AssetBundleName"] = "smoker_cigars.bundle"
    bundle.save_typetree(bt)
    for i in [i for i in sf.objects if i not in clips and i != bundle.path_id]:
        del sf.objects[i]
    sf.mark_changed()
    # a file name of its own inside: Unity refuses a second bundle holding a file of the first one's name
    for n in [n for n in env.file.files if n.endswith((".resS", ".resource"))]:
        del env.file.files[n]
    env.file.files = {CAB: sf}
    sf.name = CAB
    env.file.mark_changed()
    data = env.file.save(packer="original")
    with open(OUT, "wb") as fh:
        fh.write(data)
    env2 = UnityPy.load(OUT)
    have, other = {}, []
    for o in env2.objects:
        if o.type.name == "AnimationClip":
            t = o.read_typetree()
            have[t["m_Name"]] = float(np.abs(cliplib.decode(t)[1] - built[t["m_Name"]][1]).max())
        elif o.type.name != "AssetBundle":
            other.append(o.type.name)
    if set(have) != set(built) or other or list(env2.file.files) != [CAB] or CAB == bundle_clean.CAB:
        sys.exit(f"the bundle isn't right: clips {sorted(have)}, others {other}, files {list(env2.file.files)}")
    print(f"wrote {OUT} ({os.path.getsize(OUT)} bytes), {len(have)} clips, read-back error {max(have.values()):.1e}")


def main():
    ap = argparse.ArgumentParser()
    for a in ("--spt", "--art", "--cigars", "--work"):
        ap.add_argument(a, required=True)
    ap.add_argument("--tools")
    ap.add_argument("--box")
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--write-only", action="store_true")
    args = ap.parse_args()
    os.makedirs(args.work, exist_ok=True)
    if args.box:
        return worker(args)
    boxes = ("gavan", "dozor", "port")
    if not args.write_only:
        if args.tools:                      # (the lighters' own part of it, once: the boxes share it)
            missing = [t for t in cigar_tools.TOOLS if not os.path.exists(cigar_tools.path_of(args.work, args.tools, t))]
            made = [subprocess.Popen([sys.executable, cigar_tools.__file__, "--spt", args.spt, "--tools", args.tools, "--work", args.work, "--tool", t]) for t in missing]
            if any([m.wait() for m in made]):
                sys.exit("a lighter's kit failed")
        jobs = []
        for b in boxes:
            log = open(os.path.join(args.work, b + ".log"), "w")
            jobs.append((b, subprocess.Popen([sys.executable] + sys.argv + ["--box", b], stdout=log, stderr=subprocess.STDOUT)))
        bad = [b for b, j in jobs if j.wait() != 0]
        for b in boxes:
            print(f"=== {b}\n" + open(os.path.join(args.work, b + ".log")).read())
        if bad:
            sys.exit(f"failed: {bad}")
    if not args.check:
        write(args, boxes)


if __name__ == "__main__":
    main()
