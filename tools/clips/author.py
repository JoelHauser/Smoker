"""Rebuild unity/Build/smoker.bundle from unity/Source/smoker.base.bundle with authored smoking clips.

    python -I tools/clips/author.py --spt H:/SPT4.1.X [--check] [--preview DIR]

Needs Python 3 with UnityPy, numpy and Pillow, and an SPT 4.1 install (the hands prefab the clips drive, the
hands mesh and the Crickent lighter for previews). The clips are authored in style_classic.py (poses and
timing) through choreo.py (IK, fingers, props) and build.py (curves); smoker_abort keeps the shipped clip.
"""
import argparse
import copy
import hashlib
import os
import sys

import numpy as np
import UnityPy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build  # noqa: E402
import choreo  # noqa: E402
import cliplib  # noqa: E402
import overrides  # noqa: E402
import rigfk  # noqa: E402
import style_tools  # noqa: E402

REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BASE = os.path.join(REPO, "unity", "Source", "smoker.base.bundle")
OUT = os.path.join(REPO, "unity", "Build", "smoker.bundle")


def event(time, name, data="", number=0):
    return {"time": float(time), "functionName": name, "data": data, "objectReferenceParameter": {"m_FileID": 0, "m_PathID": 0},
            "floatParameter": 0.0, "intParameter": int(number), "messageOptions": 0}


# variant clips added to the bundle, and the clip each is cloned from (same bindings)
TOOL_STARTS = {"smoker_start_zibbo": "zibbo", "smoker_start_surv": "surv", "smoker_start_match": "match",
               "smoker_start_hunt": "hunt", "smoker_start_zibbo_b": "zibbo", "smoker_start_surv_b": "surv",
               "smoker_start_zibbo_o": "zibbo", "smoker_start_surv_o": "surv"}
# (_b: two flicks, the first a dud; _o: open, no shield (Joel 2026-12-04); a golden cigarette is lit with the single shielded flick on these)
NO_GOLD = ("smoker_start_zibbo_b", "smoker_start_surv_b", "smoker_start_zibbo_o", "smoker_start_surv_o")
# the golden cigarette's light-ups (golden.py): every light-up again with the reveal and twirl inserted
LIGHT_STARTS = ["smoker_start", "smoker_start_b", "smoker_start_c"] + list(TOOL_STARTS)
GOLD = {n + "_goldencig": n for n in LIGHT_STARTS if n not in NO_GOLD}
# each session holds the cigarette in one grip (Joel, 2026-11-28): the clips once per grip, the V's under the plain names
GRIPS = {"v": "", "pinch": "_pinch", "cupped": "_cupped"}
GRIP_STARTS = [n for n in LIGHT_STARTS if n not in ("smoker_start_match", "smoker_start_hunt")]      # (matches: the V only)
VARIANTS = {**{g: "smoker_start" for g in GOLD}, "smoker_start_b": "smoker_start", "smoker_start_c": "smoker_start",
            **{n: "smoker_start" for n in TOOL_STARTS}, "smoker_flick_b": "smoker_flick", "smoker_flick_c": "smoker_flick",
            "smoker_lower": "smoker_abort", "smoker_smoke_pinch": "smoker_smoke_1", "smoker_smoke_cupped": "smoker_smoke_1"}
for _g in ("_pinch", "_cupped"):
    for _n in GRIP_STARTS:
        VARIANTS[_n + _g] = "smoker_start"
        if _n not in NO_GOLD:
            VARIANTS[_n + _g + "_goldencig"] = "smoker_start"
            GOLD[_n + _g + "_goldencig"] = _n + _g
    for _n in ("smoker_flick", "smoker_flick_b", "smoker_flick_c"):
        VARIANTS[_n + _g] = "smoker_flick"
    VARIANTS["smoker_lower" + _g] = "smoker_abort"

# the second pack start (pack.py STARTS, Joel 2026-11-30): every light-up and golden again, as <name>_pull (not the matches)
for _n in [n for n in list(VARIANTS) + ["smoker_start"] if n.startswith("smoker_start") and "_match" not in n and "_hunt" not in n]:
    VARIANTS[_n + "_pull"] = "smoker_start"

# the last cigarette's start (pack.py start "last", 2026-12-03): the pack crumpled and thrown, after the one-strike light-ups only (ClipLibrary.LightFor),
# every grip and their goldens, as <name>_last
LAST_STARTS = ("smoker_start", "smoker_start_zibbo", "smoker_start_surv")
for _n in LAST_STARTS:
    for _g in GRIPS.values():
        VARIANTS[_n + _g + "_last"] = "smoker_start"
        VARIANTS[_n + _g + "_goldencig_last"] = "smoker_start"
        for _k in ("_b", "_c"):
            VARIANTS[_n + _g + "_last" + _k] = "smoker_start"           # (pack.LAST_KINDS)
            VARIANTS[_n + _g + "_goldencig" + _k] = "smoker_start"      # (golden.KINDS, the mouth start)

# the match light-ups (matches and hunting matches, golden ones too). Joel 2026-12-05: "the matches of all sort should never go into the
# build unless I say so": by default they are neither solved nor in the bundle (bundle_clean drops them, its check refuses a bundle
# that has one); --with-matches builds them. (--skip-matches, keeping the previous bundle's curves, is only meaningful with it.)
MATCH_CLIPS = ("smoker_start_match", "smoker_start_hunt")
MATCH_ALL = MATCH_CLIPS + tuple(n + "_goldencig" for n in MATCH_CLIPS)

# the clips the tool checks and closeups know (the golden ones look up their own shifted timeline by clip name)
CHECK_TOOLS = {**TOOL_STARTS, **{g: TOOL_STARTS[b] for g, b in GOLD.items() if b in TOOL_STARTS}}


def clone_clips(env, objs, wanted):
    """New AnimationClip assets in the bundle, each copied from its template (same bindings) and listed in the
    bundle's container so AssetBundle.LoadAllAssets returns it. Path ids are derived from the names. UnityPy reads an
    object from its original bytes even after save_typetree, so the bundle's container is edited once for all."""
    bundle = next(o for o in env.objects if o.type.name == "AssetBundle")
    bt = bundle.read_typetree()
    for name, base in wanted.items():
        template = objs[base]
        sf = template.assets_file
        new_id = int.from_bytes(hashlib.sha1(name.encode()).digest()[:8], "little", signed=True)
        if new_id in sf.objects:
            sys.exit(f"path id clash for {name}")
        obj = copy.copy(template)
        obj.path_id = new_id
        sf.objects[new_id] = obj
        tree = template.read_typetree()
        tree["m_Name"] = name
        obj.save_typetree(tree)
        bt["m_PreloadTable"].append({"m_FileID": 0, "m_PathID": new_id})
        bt["m_Container"].append((f"assets/smoker/animations/{name}.anim",
                                  {"preloadIndex": len(bt["m_PreloadTable"]) - 1, "preloadSize": 1,
                                   "asset": {"m_FileID": 0, "m_PathID": new_id}}))
    bt["m_Container"].sort(key=lambda kv: kv[0])
    bundle.save_typetree(bt)


# what a light-up's name can end with after its grip: every one hands over to that grip's smoking clip
JOIN_ENDS = ("", "_goldencig", "_pull", "_goldencig_pull", "_last", "_goldencig_last", "_last_b", "_last_c", "_goldencig_b", "_goldencig_c")


def continuity(rest, parent, chans, built, style, shipped_start, shipped_chans):
    """Every place the game or SmokeEvents moves from one clip frame to another without a blend (or with a short
    one), compared on the IK markers, the elbow goals and the prop carriers (cm) and every bone rotation (deg)."""
    watch = [rigfk.find(rest, n) for n in ("weapon_R_IK_marker", "weapon_L_IK_marker", "Bend_Goal_Right", "Bend_Goal_Left")]
    watch += [choreo.CIG_CARRIER]          # (the lighter carrier is parked wherever while the lighter is hidden)

    def snap(name, f):
        values = built[name][0] if name != "SHIPPED start" else shipped_start
        ch = chans[name] if name != "SHIPPED start" else shipped_chans
        f = f % len(values)
        pose = rigfk.Pose(rest, parent, ch, values)
        pos = {p: pose.world(f, p)[0] for p in watch}
        rots = {(p, a): values[f, ix] for p, a, ix in ch if a == 2 and "Camera" not in p and p != choreo.LIGHTER_CARRIER}
        return pos, rots

    def diff(a, b):
        cm = max(np.linalg.norm(a[0][p] - b[0][p]) * 100 for p in a[0])
        deg = max(np.degrees(2 * np.arccos(min(1.0, abs(float(np.dot(a[1][k], b[1][k])))))) for k in a[1] if k in b[1])
        return cm, deg

    def signs(a, b):
        """Rotation curves whose keys on the two sides of a boundary have opposite signs (a crossfade between them
        would pass through ~0 if the blend doesn't correct for it)."""
        return [k[0].split("/")[-1] for k in a[1] if k in b[1] and float(np.dot(a[1][k], b[1][k])) < 0]

    rate = build.RATE
    smoke0 = snap("smoker_smoke_1", 0)
    pairs = [("SHIPPED start f0 -> start f0 (off screen, swap)", snap("SHIPPED start", 0), snap("smoker_start", 0)),
             ("SHIPPED start f0 -> start_b f0 (off screen, swap)", snap("SHIPPED start", 0), snap("smoker_start_b", 0)),
             ("start end -> smoke f0", snap("smoker_start", -1), smoke0),
             ("start_b end -> smoke f0", snap("smoker_start_b", -1), smoke0),
             ("SHIPPED start f0 -> start_c f0 (off screen, swap)", snap("SHIPPED start", 0), snap("smoker_start_c", 0)),
             ("start_c end -> smoke f0", snap("smoker_start_c", -1), smoke0),
             *[p for n in TOOL_STARTS if n in built for p in (
                 (f"SHIPPED start f0 -> {n} f0 (off screen, swap)", snap("SHIPPED start", 0), snap(n, 0)),
                 (f"{n} end -> smoke f0", snap(n, -1), smoke0))],
             ("smoke f0 -> lower f0", smoke0, snap("smoker_lower", 0)),
             ("lower end -> abort", snap("smoker_lower", -1), snap("smoker_abort", 0)),
             ("abort -> SHIPPED start f0 (weapon swap)", snap("smoker_abort", 0), snap("SHIPPED start", 0))]
    for n in (n for n in ("smoker_flick", "smoker_flick_b", "smoker_flick_c") if n in built):
        pairs += [(f"smoke f0 -> {n} f0", smoke0, snap(n, 0)), (f"{n} end -> abort", snap(n, -1), snap("smoker_abort", 0))]
    for name, a, b in style.segments:
        if name == "pad":
            continue
        pairs += [(f"segment {name} start", snap("smoker_smoke_1", int(round(a * rate))), smoke0),
                  (f"segment {name} jump-off (end - 1 frame)", snap("smoker_smoke_1", int(round(b * rate)) - 1), smoke0)]
    # the grips' libraries: frame 0 is the V (the light-up hands over there); grip_in ends on the grip's rest, every
    # other segment starts and leaves there; grip_out ends on the V the discards start from
    for g, table in getattr(style, "grip_segments", {}).items():
        clip = f"smoker_smoke_{g}"
        if clip not in built:
            continue
        grip_rest = snap(clip, 0)
        pairs += [(f"{n} end -> {clip} f0", snap(n, -1), grip_rest) for n in built
                  if n.startswith("smoker_start") and n.endswith(tuple(f"_{g}{e}" for e in JOIN_ENDS))]
        pairs += [(f"{clip} f0 -> {n}_{g} f0", grip_rest, snap(f"{n}_{g}", 0)) for n in ("smoker_flick", "smoker_flick_b", "smoker_flick_c", "smoker_lower")
                  if f"{n}_{g}" in built]
        for name, a_, b_ in table:
            if name != "pad" and grip_rest is not None:
                pairs += [(f"{g}: segment {name} start", snap(clip, int(round(a_ * rate))), grip_rest),
                          (f"{g}: segment {name} jump-off", snap(clip, int(round(b_ * rate)) - 1), grip_rest)]
    # the V's goldens and second / last pack starts (the loop above has the plain ones only)
    pairs += [(f"{n} end -> smoke f0", snap(n, -1), smoke0) for n in built if n.startswith("smoker_start") and n.endswith(JOIN_ENDS[1:])
              and "_pinch" not in n and "_cupped" not in n]
    worst, flipped = 0.0, 0
    for label, a, b in pairs:
        cm, deg = diff(a, b)
        s = signs(a, b) if "SHIPPED" not in label else []
        flipped += len(s)
        if "swap" not in label:
            worst = max(worst, cm)
        print(f"   continuity {label}: {cm:.2f} cm, {deg:.1f} deg{f', opposite signs: {s}' if s else ''}")
    print(f"   continuity worst {worst:.2f} cm; opposite-sign curves at boundaries {flipped}")


# the SurvL's light-ups (and their goldens) are built by a second style made at style_classic.LIP_DIR_SURV (Joel, 2026-12-02:
# the others' cigarette lies steeper, LIP_DIR_LIGHT; the SurvL's fits break there)
SURV_STARTS = ("smoker_start_surv", "smoker_start_surv_b", "smoker_start_surv_o")
STYLE_TABLES = ("reports", "lips_window", "contact_times", "moments", "timelines", "tracks", "tool_grips")


def style_for(name, style, surv_style):
    return surv_style if surv_style is not None and name.startswith(SURV_STARTS) else style


ROLL_OVER = 0.6


def rolled_onto(clip, deg):
    """The clip with the cigarette in the hand turned deg about itself over its last ROLL_OVER s. The two styles' canon_roll differ by
    ~5 deg (V, cupped), and the smoking clips have the main one's: the SurvL's cigarette snapped by that at the end (2026-12-02)."""
    from style_classic import ease
    length, frame, events, bi, bo = clip

    def rframe(t):
        hands, props, flags, dip = frame(t)
        c = props.get("cigarette")
        u = ease((t - (length - ROLL_OVER)) / ROLL_OVER)
        if u > 0.0 and c is not None and c[0] == "hand":
            q = rigfk.qmul(np.asarray(c[2][1], float), rigfk.qaxis((0.0, 0.0, 1.0), deg * u))
            props = dict(props, cigarette=("hand", c[1], (c[2][0], q)))
        return hands, props, flags, dip
    return length, rframe, events, bi, bo


def merge_tables(style, surv_style):
    """The per-clip tables the checks and pack.register read, for the clips surv_style built (every key naming the SurvL)."""
    if surv_style is None:
        return
    for table in STYLE_TABLES:
        src = getattr(surv_style, table, None)
        if not src:
            continue
        dst = getattr(style, table, None)
        if dst is None:
            dst = {}
            setattr(style, table, dst)
        for k, v in src.items():
            if "surv" in k:
                dst[k] = v


def tool_plan(style, args, matches=True, surv_style=None):
    """The tool light-ups to build: all of them, or (checking only) just the ones asked for. The SurvL's by surv_style."""
    surv = surv_style if surv_style is not None else style
    want = {n[:-10] if n.endswith("_goldencig") else n for n in args.only.split(",")} if (args.only and args.check) else set(TOOL_STARTS)
    if getattr(args, "skip_matches", False) or not matches or not getattr(args, "with_matches", False):
        want -= set(MATCH_CLIPS)
    makers = {"smoker_start_zibbo": style.start_zibbo, "smoker_start_surv": surv.start_surv,
              "smoker_start_zibbo_b": lambda: style.start_zibbo(double=True), "smoker_start_surv_b": lambda: surv.start_surv(double=True),
              "smoker_start_zibbo_o": lambda: style.start_zibbo(open_=True), "smoker_start_surv_o": lambda: surv.start_surv(open_=True),
              "smoker_start_match": style.start_match, "smoker_start_hunt": lambda: style.start_match(hunt=True)}
    out = {}
    for name in TOOL_STARTS:
        if name in want:
            print(f"building {name}", flush=True)
            out[name] = ("smoker_start", makers[name]())
    merge_tables(style, surv_style)
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True, help="SPT 4.1 install")
    ap.add_argument("--check", action="store_true", help="build and measure, do not write the bundle")
    ap.add_argument("--preview", help="write preview contact sheets to this folder")
    ap.add_argument("--dump", help="save the built curves to this .npz (to compare builds)")
    ap.add_argument("--contact", action="store_true", help="clipping and contact, every frame of the tool clips, on the "
                    "thickest and the thinnest hands meshes and the default one")
    ap.add_argument("--closeups", help="close-up contact sheets and GIFs of the tool clips into this folder")
    ap.add_argument("--only", help="comma-separated tool clips for --contact/--closeups (default all); with --check, the "
                    "other tool clips aren't built")
    ap.add_argument("--full", action="store_true", help="--contact on five hands meshes, every other frame")
    ap.add_argument("--no-overrides", action="store_true", help="build without the hand edits in tools/clips/overrides")
    ap.add_argument("--framing", help="write where each clip's cigarette and hands land on screen (FOV 50/65/75) to this "
                    "file (framing.py); with --check, stop there")
    ap.add_argument("--stall-minutes", type=float, default=8.0, help="exit with the stack of every thread (code 3) if "
                    "nothing is printed for this long (stall.py; 0 disables)")
    ap.add_argument("--views", help="grip views (FP camera + side close-ups) of the clips just built into this folder (grip_views.py)")
    ap.add_argument("--with-matches", action="store_true", help="build the match light-ups and put them in the bundle (off by default: "
                    "Joel's word only)")
    ap.add_argument("--skip-matches", action="store_true", help="don't re-solve the match light-ups (held back from release): "
                    "keep their curves from the current unity/Build/smoker.bundle")
    ap.add_argument("--audit", help="hand-cigarette contact over every held-cigarette clip on several gloves (grip_audit.py) "
                    "to this file")
    ap.add_argument("--light-audit", help="thumbs, flow (speed jumps, stops, wrist flips), flame and shield cover of the light-ups "
                    "(light_audit.py) to this file")
    ap.add_argument("--lightups-only", action="store_true", help="with --check: build only the light-ups (and the smoking clip's "
                    "first segment, the lower and the abort, which the continuity checks need): no grip libraries, discards or golden "
                    "clips (a stage-3 check in minutes instead of ~15)")
    ap.add_argument("--no-pack", action="store_true", help="build the light-ups without the pack startup (pack.py)")
    ap.add_argument("--art", required=True, help="tools/art output folder (tools.json: the ignition tools' geometry; OBJs for previews)")
    ap.add_argument("--grips", help="split build (split_build.py): build only these grips' clips (comma-separated: v, pinch, cupped)")
    ap.add_argument("--emit", help="split build: save the clips built here (raw curves, events, reports) to this file and stop")
    ap.add_argument("--gather", help="split build: comma-separated --emit files; check, dump and write them as one build (no fitting here)")
    args = ap.parse_args()
    if args.gather and (args.emit or args.grips or args.preview or args.views or args.audit or args.light_audit or args.contact
                        or args.closeups or args.framing or args.lightups_only):
        sys.exit("--gather only checks, dumps and writes what the workers built")
    import stall
    stall.arm(args.stall_minutes)

    rest, parent = rigfk.load_rig(args.spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    env = UnityPy.load(BASE)
    # the variant clips are new assets: clone them all in one pass, then reload, so every clip is an independent
    # object (a shallow-copied ObjectReader keeps reading its template's bytes after its own save)
    objs = {o.read_typetree()["m_Name"]: o for o in env.objects if o.type.name == "AnimationClip"}
    missing = {n: b for n, b in VARIANTS.items() if n not in objs}
    if missing:
        clone_clips(env, objs, missing)
        env = UnityPy.load(env.file.save(packer="original"))
    objs = {o.read_typetree()["m_Name"]: o for o in env.objects if o.type.name == "AnimationClip"}
    trees = {n: o.read_typetree() for n, o in objs.items()}
    decoded = {n: cliplib.decode(t) for n, t in trees.items()}
    chans = {n: cliplib.channels(t, paths) for n, t in trees.items()}
    unknown = {p for c in chans.values() for p, a, _ in c if p.startswith("?")}
    if unknown:
        sys.exit(f"unresolved bindings {unknown}: the rig or the bundle changed")

    ref_name = "smoker_smoke_1"
    ref = rigfk.Pose(rest, parent, chans[ref_name], decoded[ref_name][1].copy())
    rig = choreo.Rig(rest, parent, ref, 0)
    if args.gather:
        return finish(args, rest, parent, rig, env, objs, chans, decoded, *gathered(args.gather))
    # the tools' grips and contacts are fitted on the game's glove meshes (the thickest tops': handset.FIT)
    import grasp
    import handset
    import lab
    import style_classic
    scene0 = lab.Scene(args.spt, BASE, rig, chans["smoker_start"])
    grasp.CACHE = os.path.join(args.art, "fitcache")
    probe = grasp.Probe(scene0, rig, chans["smoker_start"], build.base_row(rig, chans["smoker_start"]),
                        handset.load(args.spt, handset.FIT + [handset.DEFAULT]))

    def make_style(lip_dir=None):
        st = style_tools.Tools(rig, args.art, lip_dir)
        # the hands where the game first shows them (the shipped light-up's frame 0; the shipped abort holds the same pose)
        st.set_entry(rigfk.Pose(rest, parent, chans["smoker_start"], decoded["smoker_start"][1]))
        st.probe = probe
        if args.with_matches:
            st.fit_match_grip()             # (only the match light-ups use it)
        return st
    style = make_style()
    surv_style = make_style(style_classic.LIP_DIR_SURV) if tuple(style_classic.LIP_DIR_SURV) != tuple(style.lip_dir_light) else None
    import pack
    packer = None if args.no_pack else pack.PackStart(style)
    if packer is not None:
        print(f"pack: {packer.report}", flush=True)
    print(f"style {style.name}: lighter yaw/tilt {style.lighter_yaw}, left wrist at the light "
          f"(flex, deviation, twist) {np.round(style.l_light_wrist, 0)}")

    # clip name -> (the base clip it is built on: bindings, blend-in/out source; the clip)
    import golden
    gold = golden.Golden(style)
    surv_gold = golden.Golden(surv_style) if surv_style is not None else gold
    grips = args.grips.split(",") if args.grips else list(GRIPS)
    unknown_grips = set(grips) - set(GRIPS)
    if unknown_grips:
        sys.exit(f"--grips: no such grip {sorted(unknown_grips)}")
    plan = {"smoker_abort": ("smoker_abort", style.abort())} if "v" in grips else {}
    for grip, suf in GRIPS.items():
        if grip not in grips:
            continue
        print(f"grip {grip}", flush=True)
        style.using(grip)
        if surv_style is not None:
            surv_style.using(grip)
        starts = {"smoker_start": ("smoker_start", style.start("shield")), "smoker_start_b": ("smoker_start", style.start("twostrike")),
                  "smoker_start_c": ("smoker_start", style.start("open")), **tool_plan(style, args, grip == "v", surv_style)}
        def copy_tables(src, dst):
            """The per-clip tables the checks read, for a second wrapping of the same light-up (pack.register then shifts each)."""
            for table in ("lips_window", "contact_times", "moments", "timelines", "tracks"):
                tab = getattr(style, table, None)
                if tab is not None and src in tab:
                    tab[dst] = list(tab[src]) if isinstance(tab[src], list) else tab[src]

        for n, (base, clip) in starts.items():
            st = style_for(n, style, surv_style)
            clip = st.rolled(clip, grip)
            if st is not style:
                clip = rolled_onto(clip, (style.canon_roll()[grip] - st.canon_roll()[grip] + 180.0) % 360.0 - 180.0)
            for s_ in {id(style): style, id(st): st}.values():
                if suf and n + suf not in s_.lips_window and n in s_.lips_window:
                    s_.lips_window[n + suf] = s_.lips_window[n]
            if not args.lightups_only and n + suf + "_goldencig" in GOLD:
                print(f"  golden {n + suf}", flush=True)
                gclip = golden.golden_clip(st, surv_gold if st is surv_style else gold, clip, n + suf + "_goldencig", n + suf)
                merge_tables(style, surv_style)
                if packer is not None:
                    gname = n + suf + "_goldencig"
                    if gname + pack.PULL_SUFFIX in VARIANTS:
                        copy_tables(gname, gname + pack.PULL_SUFFIX)
                        plan[gname + pack.PULL_SUFFIX] = ("smoker_start", packer.build(gclip, gname + pack.PULL_SUFFIX, golden=True, start="draw"))
                        pack.register(style, gname + pack.PULL_SUFFIX, golden=True, start="draw")
                    if gname + pack.LAST_SUFFIX in VARIANTS:
                        copy_tables(gname, gname + pack.LAST_SUFFIX)
                        plan[gname + pack.LAST_SUFFIX] = ("smoker_start", packer.build(gclip, gname + pack.LAST_SUFFIX, golden=True, start="last"))
                        pack.register(style, gname + pack.LAST_SUFFIX, golden=True, start="last")
                    gclip = packer.build(gclip, gname, golden=True)
                    pack.register(style, gname, golden=True)
                plan[n + suf + "_goldencig"] = ("smoker_start", gclip)
                for kind in golden.KINDS[1:]:
                    kname = n + suf + "_goldencig" + kind
                    if kname not in VARIANTS or packer is None:
                        continue
                    g_ = surv_gold if st is surv_style else gold
                    g_.kind = kind
                    kclip = golden.golden_clip(st, g_, clip, kname, n + suf)
                    g_.kind = ""
                    merge_tables(style, surv_style)
                    plan[kname] = ("smoker_start", packer.build(kclip, kname, golden=True))
                    pack.register(style, kname, golden=True)
            # the pack startup in front of every light-up (after the golden one is made from the plain clip)
            if packer is not None:
                print(f"  pack {n + suf} (+{pack.PULL_SUFFIX})", flush=True)
                if n + suf + pack.PULL_SUFFIX in VARIANTS:
                    copy_tables(n + suf, n + suf + pack.PULL_SUFFIX)
                    plan[n + suf + pack.PULL_SUFFIX] = (base, packer.build(clip, n + suf + pack.PULL_SUFFIX, start="draw"))
                    pack.register(style, n + suf + pack.PULL_SUFFIX, start="draw")
                if n + suf + pack.LAST_SUFFIX in VARIANTS:
                    copy_tables(n + suf, n + suf + pack.LAST_SUFFIX)
                    plan[n + suf + pack.LAST_SUFFIX] = (base, packer.build(clip, n + suf + pack.LAST_SUFFIX, start="last"))
                    pack.register(style, n + suf + pack.LAST_SUFFIX, start="last")
                    for kind in pack.LAST_KINDS[1:]:
                        kname = n + suf + pack.LAST_SUFFIX + kind
                        copy_tables(n + suf, kname)
                        packer.kind = kind
                        plan[kname] = (base, packer.build(clip, kname, start="last"))
                        packer.kind = ""
                        pack.register(style, kname, start="last")
                clip = packer.build(clip, n + suf)
                pack.register(style, n + suf)
            plan[n + suf] = (base, clip)
        lib = style.smoke_library() if grip == "v" else style.grip_library(grip)
        style.using(grip)
        plan["smoker_smoke_1" if grip == "v" else "smoker_smoke" + suf] = ("smoker_smoke_1", style.rolled(lib, grip))
        for n, k in (("smoker_flick", 0), ("smoker_flick_b", 1), ("smoker_flick_c", 2)):
            plan[n + suf] = ("smoker_flick", style.rolled(style.flick(k), grip))
        plan["smoker_lower" + suf] = ("smoker_abort", style.rolled(style.lower(), grip))
    style.using("v")
    if surv_style is not None:
        surv_style.using("v")
    if args.lightups_only:
        if not args.check:
            sys.exit("--lightups-only is for checks (--check): a written bundle needs every clip")
        plan = {n: c for n, c in plan.items() if not n.startswith("smoker_flick") and n not in ("smoker_smoke_pinch", "smoker_smoke_cupped")}
    print(f"golden: {gold.report}")
    if args.framing:
        import framing
        framing.report(rig, style, plan, args.framing, golden)
        if args.check:
            return
    # (a split-build worker without the V grip has no V smoking library: its tables aren't there)
    print(f"shield: {getattr(style, 'shield_report', None)}")
    print(f"tools: {style.reports}; match pinch gap {style.pinch_gap * 100:.2f} cm")
    print(f"smoke segments{[(n, round(a, 2), round(b, 2)) for n, a, b in getattr(style, 'segments', [])]}")
    print(f"inspect wrist (flex, deviation, twist) {[list(w) for w in getattr(style, 'inspect_wrist', [])]}")
    print(f"style wrists (flex, deviation, twist) {({k: [float(x) for x in v] for k, v in getattr(style, 'style_wrists', {}).items()})}")
    if args.emit:
        # a worker (split_build.py): the curves as build_clip makes them with no sign reference (the gatherer gives every curve the
        # smoking clip's sign, as the one-process build does), with their events and per-frame reports
        import pickle
        raw = {}
        for name, (base, clip) in plan.items():
            values, reports, events = build.build_clip(rig, style, chans[base], decoded[base][1], clip, None)
            raw[name] = (base, values, reports, events)
            print(f"  built {name}", flush=True)
        tables = {"segments": list(getattr(style, "segments", [])), "grip_segments": dict(getattr(style, "grip_segments", {}))}
        with open(args.emit, "wb") as fh:
            pickle.dump({"order": list(plan), "raw": raw, "tables": tables}, fh)
        print(f"emitted {len(raw)} clips to {args.emit}", flush=True)
        return
    raw = {}
    for name, (base, clip) in plan.items():
        raw[name] = (base, None, None, None)
    return finish(args, rest, parent, rig, env, objs, chans, decoded, list(plan), raw, style, plan)


def gathered(files):
    """The workers' emitted clips as one build: their order (the grips' order, abort first), the raw clips and the tables continuity
    reads (style.segments: the V grip's worker, grip_segments: the others')."""
    import pickle
    import types
    order, raw, tables = [], {}, {"segments": [], "grip_segments": {}}
    for f in files.split(","):
        with open(f, "rb") as fh:
            part = pickle.load(fh)
        dup = set(part["raw"]) & set(raw)
        if dup:
            sys.exit(f"--gather: {sorted(dup)} built twice")
        order += part["order"]
        raw.update(part["raw"])
        tables["segments"] += part["tables"]["segments"]
        tables["grip_segments"].update(part["tables"]["grip_segments"])
    return order, raw, types.SimpleNamespace(**tables), None


def finish(args, rest, parent, rig, env, objs, chans, decoded, order, raw, style, plan):
    """Build (or take the workers') curves, check them, dump and write the bundle. plan None: every clip comes from raw (--gather)."""
    built, clip_chans = {}, {}
    ref = None
    for name in ["smoker_smoke_1"] + [n for n in order if n != "smoker_smoke_1"]:
        if plan is not None:
            base, clip = plan[name]
            values, reports, events = build.build_clip(rig, style, chans[base], decoded[base][1], clip, ref)
        else:
            base, values, reports, events = raw[name]
            # (built with no reference: each curve then takes the sign whose first key is nearer the smoking clip's, exactly as
            # build.hemispheres does with one; the later keys follow their first)
            for p, a, ix in chans[base]:
                r = ref.get(p) if (a == 2 and ref) else None
                if r is not None and np.dot(values[0, ix], r) < 0:
                    values[:, ix] = -values[:, ix]
        clip_chans[name] = chans[base]
        if ref is None:
            ref = {p: values[0, ix].copy() for p, a, ix in chans[base] if a == 2}
        if not args.no_overrides:
            note = overrides.apply(name, chans[base], values)   # animimport hand edits (tools/clips/overrides)
            if note:
                print(f"   {note}")
        events = sorted(events, key=lambda e: e[0])
        built[name] = (values, events)
        wr = {s: np.array([r[1][s]["wrist"] for r in reports]) for s in "LR"}
        over = {s: sum(r[1][s]["overreach"] for r in reports) for s in "LR"}
        print(f"{name}: {len(values)} frames, events {[(round(e[0], 2), e[1]) + tuple(e[3:]) for e in events]}")
        print(f"   motion {build.check(rig, chans[base], values)}")
        between = build.between_keys(rig, chans[base], values)
        print(f"   between keys (as the game samples them) {between}")
        if between["min |q|"] < 0.9:
            sys.exit(f"{name}: a rotation curve passes |q| {between['min |q|']} between keys (a sign flip): the bone spins there")
        for s in "LR":
            print(f"   {s} wrist flex {wr[s][:, 0].min():.0f}..{wr[s][:, 0].max():.0f}, deviation {wr[s][:, 1].min():.0f}.."
                  f"{wr[s][:, 1].max():.0f}, twist {wr[s][:, 2].min():.0f}..{wr[s][:, 2].max():.0f}; overreach frames {over[s]}")
            # every frame (not only the keys) past the comfort limits the key check uses (_light_clip: 75 / 40 / 100 deg)
            past = [round(float(r[0]), 2) for r, w in zip(reports, wr[s]) if abs(w[0]) > 75 or abs(w[1]) > 40 or abs(w[2]) > 100]
            if past and (name.startswith("smoker_start_") or s == "R"):
                # 2026-11-27: every clip's right hand (the grip libraries had a -86 deg flex nobody saw), with the worst
                # wrist and, in a segmented clip, which segment each frame is in
                worst = max(zip(reports, wr[s]), key=lambda x: max(abs(x[1][0]) - 75, abs(x[1][1]) - 40, abs(x[1][2]) - 100))
                segs = [(n, a_, b_) for n, a_, b_ in (getattr(style, "segments", []) if name == "smoker_smoke_1" else
                        getattr(style, "grip_segments", {}).get(name.rsplit("_", 1)[-1], []) if name.startswith("smoker_smoke_") else [])]
                where = sorted({n for t in past for n, a_, b_ in segs if a_ <= t < b_})
                print(f"   {s} wrist past comfort at {len(past)} frames: {past[:40]}; worst {[float(x) for x in worst[1]]} at "
                      f"{float(worst[0][0]):.2f}s{'; segments ' + str(where) if where else ''}")

    continuity(rest, parent, clip_chans, built, style, decoded["smoker_start"][1], chans["smoker_start"])

    if args.dump:
        np.savez(args.dump, **{n: v for n, (v, _) in built.items()})
    if args.preview:
        import previews
        starts = {n: a for n, a, _ in style.segments}
        picks = [("quick", 0.95), ("side", 1.2), ("side", 2.4), ("deep", 2.6), ("across", 1.6), ("across", 3.4),
                 ("glance", 1.2), ("out", 2.0), ("inspect", 2.1), ("low", 1.5), ("long", 1.0), ("classic", 1.5)]
        previews.TIMES["smoker_smoke_1"] = [round(starts[n] + t, 2) for n, t in picks if n in starts]
        previews.sheets(args.spt, BASE, rig, clip_chans, built, args.preview, style=style, tools=CHECK_TOOLS, art=args.art)
    if args.views:
        import grip_views
        grip_views.render(args.spt, BASE, rig, clip_chans, built, args.views, "after")
    if args.audit:
        import grip_audit
        grip_audit.run(args.spt, BASE, rig, style, clip_chans, built, args.audit)
    if args.light_audit:
        import json
        import light_audit
        with open(os.path.join(args.art, "tools.json")) as fh:
            light_audit.run(args.spt, BASE, rig, json.load(fh), clip_chans, built, args.light_audit)
    if args.contact or args.closeups:
        import tool_checks
        only = args.only.split(",") if args.only else list(CHECK_TOOLS)
        only = [n for n in only if n in built and n in CHECK_TOOLS]
        tool_checks.run(args.spt, BASE, rig, style, clip_chans, built, CHECK_TOOLS, only, contact=args.contact, closeups=args.closeups,
                        full=args.full)
    if args.check:
        return

    for name, (values, events) in built.items():
        obj = objs[name]
        tree = obj.read_typetree()
        stepped = [ix[0] for p, a, ix in clip_chans[name] if a == "active"]
        cliplib.encode(tree, values, events=[event(*e) for e in events], stepped=stepped)
        obj.save_typetree(tree)
    import bundle_clean
    if not args.with_matches:
        bundle_clean.UNUSED_CLIPS = set(bundle_clean.UNUSED_CLIPS) | set(MATCH_ALL)
    if args.skip_matches and args.with_matches:
        # the held-back match light-ups as the current build has them (curves and events), so the experimental setting still
        # has them; they keep the grips they were built with
        prev = UnityPy.load(OUT)
        kept = []
        for o in prev.objects:
            if o.type.name == "AnimationClip":
                t = o.read_typetree()
                if t["m_Name"] in MATCH_ALL and t["m_Name"] in objs and t["m_Name"] not in built:
                    objs[t["m_Name"]].save_typetree(t)
                    kept.append(t["m_Name"])
        print(f"kept from the previous build (not re-solved): {sorted(kept)}", flush=True)
    print(f"bundle: {bundle_clean.clean(env)}")   # clips, shaders and carrier materials only (props are built in code)
    data = env.file.save(packer="original")
    with open(OUT, "wb") as fh:
        fh.write(data)
    env2 = UnityPy.load(OUT)
    for o in env2.objects:
        if o.type.name == "AnimationClip":
            t = o.read_typetree()
            if t["m_Name"] in built:
                _, v = cliplib.decode(t)
                err = float(np.abs(v - built[t["m_Name"]][0]).max())
                print(f"  wrote {t['m_Name']}: read-back error {err:.1e}, events {[(round(e['time'], 2), e['functionName'], e['intParameter']) for e in t['m_Events']]}")
    listed = {n.rsplit("/", 1)[-1][:-5] for o in env2.objects if o.type.name == "AssetBundle"
              for n, _ in o.read_typetree()["m_Container"] if n.endswith(".anim")}
    if not set(built) <= listed:
        sys.exit(f"clips missing from the bundle's container: {sorted(set(built) - listed)}")
    problems = bundle_clean.check(env2)
    if problems:
        sys.exit("bundle not clean: " + "; ".join(problems))
    print(f"wrote {OUT} ({os.path.getsize(OUT)} bytes), container lists {sorted(listed)}")


if __name__ == "__main__":
    main()
