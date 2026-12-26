"""A cigar lit with the Zibbo (plain or golden) or the SurvL.

The lighter's own moves (the lid, the wheel, the cap, the lever, the wrist's snap shut) are the cigarettes' (style_tools.start_zibbo / start_surv); how the
hand holds it is not: HOLDS, set by hand. A KIT is that light-up's left hand cut in two, the strike (times from the flame) and the close (times from the flame's end),
every hand as it lies about the lighter's flame. relit() plays a kit in the place of the disposable's part of a finished cigar light-up: the right
hand, the cigar, the box and every time the client waits for (the strike, the coal, the handoffs) stay exactly the disposable's, so all of them
end in the same smoke. A kit needs the tools' models: --tools ART (tools/art/gameart.py wrote its game_*.obj).

    python tools/clips/cigar_tools.py --spt H:/SPT4.1.X --tools ART --work WORK --tool zibbo|surv     (author_cigar.py runs it when one is missing)
"""
import argparse
import hashlib
import json
import math
import os
import pickle
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

SOURCES = ("style_classic.py", "style_tools.py", "choreo.py", "rigfk.py", "grasp.py", "handset.py", "preview.py")
VERSION = "kit 1"                                                   # (change it with make())
TOOLS = ("zibbo", "surv")
READY, AWAY = np.array([-0.035, -0.022, -0.004]), np.array([-0.014, -0.042, -0.008])       # style_tools' ready() and away()

# flame's end (clip s): a little before the disposable's, so the lid is home as the weapon comes back up (T_HANDOFF_UP)
OUT = {"zibbo": 14.06, "surv": 13.74}
# the wrist's flick that swings the SurvL's cap shut, eased in and out (from, to, and how long it takes here; the cap keeps step with it): the
# cigarettes' moves the hand 36 mm in its first frame, out of view, and beside a cigar it is seen (motion_check: 14 mm off its path)
FLICK = {"surv": (0.165, 0.332, 0.36)}
# how long the hand then takes to drop
LEAVES = {"zibbo": 0.16, "surv": 0.30}
TOAST = {"zibbo": 0.033, "surv": 0.026}                             # the foot over the flame's root: its point on it (a petrol flame is 34 mm tall, the others ~25)
TOAST_BY = {"zibbo": (-0.45, -0.9), "surv": (0.0, -0.45, -0.8)}   # ... and its root this many of the cigar's radii left of the foot
BEYOND = {"zibbo": 0.006, "surv": 0.003}                            # ... and further from the eye: the open lid passes behind the other hand's fingers
DROPS = {"zibbo": np.array([-0.034, -0.040, 0.013]), "surv": AWAY}  # from the lips to where it is shut (the Zibbo's lid clear of the other hand)
AT_LIPS = {"zibbo": 0.004, "surv": 0.0}                             # ... and at the lips: this much lower than the disposable's (cigar.lips_aim; a wick's flame is taller)
SETTLE = np.array([-0.014, -0.012, 0.002])                          # opened and struck this far off, then up to the foot, there before its rim catches (cigar.T_EMBER)


def path_of(work, art, tool):
    h = hashlib.sha1(VERSION.encode())
    for f in [os.path.join(HERE, n) for n in SOURCES] + [os.path.join(art, "tools.json")]:
        with open(f, "rb") as fh:
            h.update(fh.read())
    return os.path.join(work, f"kit_{tool}_{h.hexdigest()[:12]}.pkl")


def load(work, art):
    """{tool: kit}, or {} without a tools folder (then only the disposable's light-ups are made)."""
    if not art:
        return {}
    out = {}
    for tool in TOOLS:
        with open(path_of(work, art, tool), "rb") as fh:
            out[tool] = pickle.load(fh)
        with open(os.path.join(art, "tools.json")) as fh:
            out[tool]["hinge"] = json.load(fh)["ZibboHinge" if tool == "zibbo" else "SurvCapHinge"]
    return out


def make(spt, art, work, tool):
    import author
    import author_cigar
    import build
    import grasp
    import handset
    import lab
    import rigfk
    import style_classic
    import style_tools
    rest, parent, chans, decoded, rig = author_cigar.rig_of(spt)
    grasp.CACHE = os.path.join(work, "fitcache")
    st = style_tools.Tools(rig, art, style_classic.LIP_DIR_SURV if tool == "surv" else None)
    if ("zibbo", "lid") not in st.gt.parts or ("surv", "lever") not in st.gt.parts:
        sys.exit(f"{art} has no game_*.obj of the lighters: run tools/art/gameart.py --spt SPT --art {art}")
    st.set_entry(rigfk.Pose(rest, parent, chans["smoker_start"], decoded["smoker_start"][1]))
    st.probe = grasp.Probe(lab.Scene(spt, author.BASE, rig, chans["smoker_start"]), rig, chans["smoker_start"], build.base_row(rig, chans["smoker_start"]),
                           handset.load(spt, handset.FIT + [handset.DEFAULT]))
    length, frame, events, _, _ = (st.start_zibbo if tool == "zibbo" else st.start_surv)(open_=True)
    name = tool + "_o"
    keys, tl = st.tracks[name][1].keys, st.timelines[name]
    on = [k / 240 for k in range(int(length * 240)) if frame(k / 240)[2]["flame"]]
    lit, out = on[0], on[-1] + 1 / 240
    ends = 0.30 if tool == "zibbo" else 0.36
    moved = lambda h, by: style_classic.with_(h, move=tuple(-by))
    strike = [(t - lit, moved(h, READY), *k) for t, h, *k in keys if lit - 0.56 <= t <= lit + 0.30]
    close = [(t - out, moved(h, AWAY), *k) for t, h, *k in keys if out - (0.23 if tool == "zibbo" else -0.10) <= t <= out + ends]
    held = [h for t, h, *k in keys if lit + 0.75 <= t < out - 0.25][0]                 # at the tip, no offset
    if tool == "surv":
        let = [(t - out, h) for t, h, *k in keys if out - 0.07 <= t <= out + 0.01]     # (the lever let go before the hand leaves)
    else:
        let = []
    mid = (lit + out) / 2
    parts = {k: ([(t - lit, v) for t, v in ks if t < mid], [(t - out, v) for t, v in ks if t >= mid]) for k, ks in tl.channels.items()}
    sounds = [e for e in events if e[1] in ("SmokerToolSound", "SmokerLighterClick")]
    G = st.G
    hx, hy = float(G["ZibboHalfX"]), float(G["ZibboHalfY"])
    if tool == "zibbo":
        flame, hinge, way = np.asarray(G["ZibboWick"], float), np.asarray(G["ZibboHinge"], float), max(float(G["ZibboLidOpen"]), -125.0)
        bulk = [np.array([x, 0.0, z]) for x in (-hx + 0.005, hx - 0.005) for z in (-0.002, 0.012, 0.026)]
        lid = [np.array([x, 0.0, z]) for x in (-hx, 0.0, hx) for z in (float(G["ZibboLidTop"]), -0.012)]
    else:
        flame, hinge, way = np.asarray(G["SurvJet"], float), np.asarray(G["SurvCapHinge"], float), -float(G["SurvCapOpen"])
        bulk = [np.array([x, 0.0, z]) for x in (-0.009, 0.006) for z in (-0.012, 0.0, 0.014, 0.030, 0.046, 0.060)]
        lid = [np.array([x, 0.0, z]) for x in (-0.012, 0.0, 0.012) for z in (float(G["SurvCapTop"]), -0.012)]
    bulk += [hinge + style_tools.ry(way) @ (p - hinge) for p in lid]
    kit = {"tool": tool, "grip": st.tool_grips[name], "flame": flame, "held": held, "strike": strike, "close": close, "let": let, "bulk": bulk, "parts": parts,
           "sounds": ([(e[0] - lit, *e[1:]) for e in sounds if e[0] < mid], [(e[0] - out, *e[1:]) for e in sounds if e[0] >= mid])}
    path = path_of(work, art, tool)
    with open(path + ".part", "wb") as fh:
        pickle.dump(kit, fh)
    os.replace(path + ".part", path)
    print(f"{tool}: lit {lit:.3f} out {out:.3f}; strike {[round(k[0], 3) for k in strike]}; close {[round(k[0], 3) for k in close]}; let {[round(k[0], 3) for k in let]}; "
          f"parts {parts}; sounds {kit['sounds']}; wrist {st.wrist('L', held)}; thumb {held.curls[1]} {held.thumb_y}")


# How they are held beside a cigar (Joel, round 12: the cigarettes' holds "look really unnatural": both lighters stood up on a clenched fist that touched
# nothing). Set by hand from a photo of a real grip and from the game's camera, not searched:
#   the Zibbo: upright out in the fingers, its hinge side in their curl, the forefinger round that side, the others folded under it, the thumb's tip on the
#   wheel and then just beside it; the SurvL: slantwise across the hand, all four fingers wrapped round it, the thumb along its side on the lever.
# seat: the tool in the palm, mm and degrees (about the thumb's axis, then in the plane of the wide face); curls and thumbs: MCP, PIP, DIP (and the thumb's
# turn), fitted to the skin of the default and the thickest gloves. strike / close / let: the thumb at each of the kit's moments.
HOLDS = {
    "zibbo": {
        "seat": (-132.0, -54.0, 45.0, 28.0, -8.0),
        "curls": {2: (24.4, 50.2, 22.4), 3: (43.1, 72.3, 32.6), 4: (49.7, 80.1, 36.2), 5: (56.3, 87.9, 39.8)},
        "thumbs": {"lid": (-7, 0, 2, 5), "flung": (-7, 1, 2, 7), "wheel": (8, 31, 18, 33), "lit": (0, 50, 55, 41)},
        "strike": [("lid", "flung", u) for u in (0.0, 0.0, 0.05, 0.4, 1.0)] + [("flung", "lit", 0.35)] + [("wheel", "lit", u) for u in (0.0, 0.0, 0.12, 0.24, 0.36, 0.48, 0.85, 1.0)],
        "close": ("wheel", "lit", 1.06),                    # (a hair further back: the lid comes down beside it)
    },
    "surv": {
        "seat": (-120.8, -44.0, 62.0, 0.0, -38.0),
        "curls": {2: (48.6, 78.8, 35.6), 3: (50.8, 81.4, 36.8), 4: (53.0, 84.0, 38.0), 5: (59.6, 91.8, 41.6)},
        "thumbs": {"cap": (-10, 22, 45, 27), "flung": (-4, 18, 37, 29), "rest": (9, 27, -2, 46), "lit": (10, 33, -2, 46)},
        "strike": [("cap", "flung", u) for u in (0.0, 0.0, 0.0, 0.2, 1.0, 1.0)] + [("rest", "lit", u) for u in (0.0, 0.0, 1.0)],
        "let": [("rest", "lit", u) for u in (1.0, 0.0)],
        "close": ("rest", "lit", 0.0),
    },
}
CAP_OPEN = -130.0                       # (all the way over, 180, the SurvL's cap would lie in the forefinger's knuckle)


def about(axis, deg):
    a = math.radians(deg)
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, -s, 0.0], [s, c, 0.0], [0.0, 0.0, 1.0]]) if axis == "z" else np.array([[c, 0.0, s], [0.0, 1.0, 0.0], [-s, 0.0, c]])


def real_hold(st, kit):
    """The kit with its lighter held as HOLDS has it. The lighter itself moves as it did (the flick, the snap shut): the hand is put round it anew."""
    import choreo
    hold, tool = HOLDS[kit["tool"]], kit["tool"]
    x, y, z, turn, slant = hold["seat"]
    m = about("z", turn) @ about("y", slant) @ np.diag([-1.0, 1.0, -1.0])
    grip = (np.array([x, y, z]) / 1000.0, choreo.frame_from(m[:, 0], m[:, 1]))

    def thumb(at):
        a, b, u = at
        return np.asarray(hold["thumbs"][a], float) * (1.0 - u) + np.asarray(hold["thumbs"][b], float) * u

    def new(h, at):
        t = thumb(at)
        palm = st.palm_from_prop(*choreo.attach(st.rig, *st.palm(h), *kit["grip"]), grip)
        return st.hand_from_palm("L", *palm, {1: tuple(t[:3]), **hold["curls"]}, {}, float(t[3]), h.hint)
    lit = hold["strike"][-1]
    assert len(hold["strike"]) == len(kit["strike"]) and len(hold.get("let", ())) == len(kit["let"]), tool
    out = {**kit, "grip": grip, "held": new(kit["held"], lit), "strike": [(dt, new(h, at), *k) for (dt, h, *k), at in zip(kit["strike"], hold["strike"])],
           "close": [(dt, new(h, hold.get("close", lit)), *k) for dt, h, *k in kit["close"]], "let": [(dt, new(h, at)) for (dt, h), at in zip(kit["let"], hold.get("let", ()))]}
    import style_tools
    if tool == "zibbo":                 # (more of the open lid than the kit has: it is what the other hand meets)
        hinge = np.asarray(kit["hinge"], float)
        lid = [np.array([x, 0.0, z]) for x in (-0.019, -0.010, 0.0, 0.010, 0.019) for z in (-0.030, -0.021, -0.012)]
        out["bulk"] = kit["bulk"][:-6] + [hinge + style_tools.ry(min(v for ks in kit["parts"][("Lid", "ry")] for _, v in ks[-1:])) @ (p - hinge) for p in lid]
    if tool == "surv":
        full = min(v for ks in kit["parts"][("Cap", "ry")] for _, v in ks)
        less = lambda v: v if v > -45.0 else -45.0 + (v + 45.0) * (CAP_OPEN + 45.0) / (full + 45.0)
        out["parts"] = {**kit["parts"], ("Cap", "ry"): tuple([(t, less(v)) for t, v in ks] for ks in kit["parts"][("Cap", "ry")])}
        hinge = np.asarray(kit["hinge"], float)
        out["bulk"] = kit["bulk"][:-6] + [hinge + style_tools.ry(CAP_OPEN - full) @ (p - hinge) for p in kit["bulk"][-6:]]
    return out


def eased(t, since, to, takes):
    """The kit's time t as played here: since .. to at an even pace becomes `takes` long, slow at both ends."""
    if t <= since:
        return t
    if t >= to:
        return t - to + since + takes
    return since + takes * (0.5 - math.sin(math.asin(1.0 - 2.0 * (t - since) / (to - since)) / 3.0))


def relit(st, name):
    """{clip name: (base clip, clip)}: the finished light-up `name` of the Cigar st with each kit's lighter instead, plain and golden."""
    import cigar
    import style_classic as sc
    import timeline as tlm
    from style_classic import Track, ease, key, with_
    out, was = {}, st.lit[name]
    c = cigar
    for tool, kit in list(getattr(st, "kits", {}).items()):
        if not kit.get("real"):
            kit = st.kits[tool] = {**real_hold(st, kit), "real": True}
        kept = {k: st.__dict__.get(k) for k in ("light_grip", "nozzle", "bulk")}
        st.light_grip, st.nozzle, st.bulk = kit["grip"], kit["flame"], kit["bulk"]
        held = kit["held"]
        late = lambda t, flick=FLICK.get(tool): eased(t, *flick) if flick else t      # (a time from the flame's end)
        root = st.flame_at(held)
        shut = with_(kit["close"][-1][1], move=tuple(DROPS[tool]))
        toast_r, T, toast = st.both_hands([(0.0, was.r_toast)], held, root, was.foot, (TOAST[tool], TOAST[tool] + 0.003), was.foot - np.array([0.0, 0.015, 0.0]), TOAST_BY[tool], 0.003,
                                          also=[k[1] for k in kit["strike"][:1]], ahead=BEYOND[tool])
        at = c.lips_aim(st.P["Radius"], AT_LIPS[tool])
        lips_r, L, lips = st.both_hands([(0.0, was.r_light)], held, root, was.tip_lips, at[0], was.tip_lips + np.array([-0.005, 0.011, 0.009]), at[1], 0.004,
                                        was.by, [shut], was.head, at[2])
        assert toast_r is was.r_toast and lips_r is was.r_light
        st.__dict__.update({k: v for k, v in kept.items() if v is not None})
        for k in [k for k, v in kept.items() if v is None]:
            del st.__dict__[k]
        lit, end = c.T_FLAME, OUT[tool]
        first, last = kit["strike"][0], kit["close"][-1]
        up = lit + first[0]
        low = st.comfortable("L", np.asarray(T(first[1]).pos) + np.array([-0.07, -0.14, -0.03]), dict(first[1].curls))
        low = with_(low, curls=dict(first[1].curls), spreads=dict(first[1].spreads), thumb_y=first[1].thumb_y)
        swap = with_(st.entry_l, curls=dict(first[1].curls), thumb_y=first[1].thumb_y)
        swap.spreads = dict(first[1].spreads)
        came = up - 1.10
        lkeys = [k for k in was.lkeys if k[0] <= c.T_STOWED + 0.12 + 1e-6]
        lkeys += [key(came, swap), key(up - 0.42, low, "pass"), key(up - 0.07, with_(T(first[1]), move=tuple(SETTLE)))]
        for dt, h, *k in kit["strike"]:
            lkeys.append(key(lit + dt, with_(T(h), move=tuple(SETTLE * (1.0 - ease((dt + 0.05) / 0.35)))), *k[:1]))
        # beside the foot as it is held in the lips, then away from it and shut
        off = end + (kit["let"][0][0] if kit["let"] else kit["close"][0][0])
        lkeys += [key(lit + 0.62, T(held)), key(c.T_GLOW, T(held)), key(c.T_LIFTS + 0.05, T(held)), key(c.T_LIPS + 0.05, L(held)), key(c.PUFFS[1][0], with_(L(held), move=(0.0, 0.002, 0.001))),
                  key(off - (0.24 if tool == "zibbo" else 0.02), L(held))]
        if tool == "zibbo":                 # (its open lid stands beyond the cigar's end: away from the eye first, clear of it, and then aside)
            lkeys.append(key(off - 0.12, with_(L(held), move=(-0.007, -0.013, 0.019)), "pass"))
        lkeys += [key(end + dt, L(h)) for dt, h in kit["let"]]
        lkeys += [key(end + late(dt), with_(L(h), move=tuple(DROPS[tool])), *k[:1]) for dt, h, *k in kit["close"]]
        gone = end + late(last[0])
        shut_h = with_(L(last[1]), move=tuple(DROPS[tool]))
        stow = st.comfortable("L", st.rest_l.pos + np.array([0.01, 0.02, 0.03]), dict(last[1].curls))
        stow = with_(stow, curls=dict(last[1].curls), thumb_y=last[1].thumb_y)
        stowed = c.T_FLAME_OUT + 0.95
        lkeys += [key(gone + LEAVES[tool], with_(shut_h, move=(-0.06, -0.09, -0.01)), "pass"), key(stowed, stow), key(stowed + 0.5, st.rest_l), key(c.LENGTH, st.rest_l)]
        left = Track(sorted(lkeys, key=lambda k: k[0]), flow=True)
        tl = tlm.Timeline()
        tl.pgrip, tl.flows = was.tl.pgrip, set(was.tl.flows)
        tl.channels = {k: list(v) for k, v in was.tl.channels.items()}
        for (part, what), (a, b) in kit["parts"].items():
            tl.keys(part, what, [(lit + t, v) for t, v in a] + [(end + late(t), v) for t, v in b])
        mine = [(lit + e[0], *e[1:]) for e in kit["sounds"][0]] + [(end + late(e[0]), *e[1:]) for e in kit["sounds"][1]]
        events = [e if e[1] != "SmokerTimeline" else (e[0], e[1], tl.spec()) for e in was.events if e[1] != "SmokerLighterClick"] + [tuple(e) for e in mine]
        put = c.T_SHUT + 0.12                   # (the box is shut and its hand still: from here the left hand is this lighter's)

        def frame(t, left=left, grip=kit["grip"], came=came, end=end):
            hands, props, flags, x = was.frame(t)
            hands = {**hands, "L": with_(left.at(t), move=was.sway(t))} if t >= put else hands
            return hands, {**props, "lighter": ("hand", "L", grip)}, {**flags, "lighter": came <= t < stowed, "flame": lit <= t < end}, x
        new = name + "_" + tool
        st.timelines[new], st.slots[new] = tl, st.slots[name]
        st.lights_report = {**getattr(st, "lights_report", {}), new: {"toast": toast, "lips": lips, "bend": [round(st.wrist_bend("L", h)) for h in (T(held), L(held), shut_h)],
                                                                      "wrist": [[round(float(x)) for x in st.wrist("L", h)] for h in (T(held), L(held), shut_h)]}}
        out[new] = ("smoker_start", (c.LENGTH, frame, events, None, None))
        out[new + "_gold"] = ("smoker_start", st.golden(new, tl, frame, events, was.r_look, was.held))
    return out


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    for a in ("--spt", "--tools", "--work", "--tool"):
        ap.add_argument(a, required=True)
    a = ap.parse_args()
    make(a.spt, a.tools, a.work, a.tool)
