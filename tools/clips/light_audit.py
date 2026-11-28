"""Light-up audit (visual pass stage 3): the lighter thumbs, the shield hand and the flow of each light-up, measured on
the curves as the game samples them (30 fps) and on the default glove mesh.

    python -I tools/clips/light_audit.py --spt H:/SPT4.1.X --bundle unity/Build/smoker.bundle --art .work/art_flap2 --out FILE
    author.py ... --light-audit FILE        (the clips just built)

Joel, 2026-11-27 (brief points 4 and 5): "~90 deg thumb bends look wrong"; lighting should be one fluid action (no
discontinuities, velocity jumps, pauses, wrist flips); the shield no longer shields; no forced camera tilt.

Per clip:
  thumbs    each left (and right) thumb joint's curl about its hinge (deg, 0 = straight) while the lighter is out, the
            worst frame and how many frames pass BEND_WARN; the base joint's total turn off its rest
  motion    both palms and the lighter: peak speed, the biggest one-frame speed change (a velocity jump, cm/s), stops
            (>= 3 frames under STOP_CMS with the hand moving faster than MOVE_CMS within 0.25 s each side, while on
            screen), the palm's fastest turn (deg/s; a wrist flip past FLIP_DPS)
  flame     lit frames: flame to tip (cm), the flame's and the tip's visibility from the eye (deg of the left/right
            glove intruding into a 3 deg cone), wind cover (share of directions round the flame, away from the face,
            blocked by each hand's glove within COVER_CM), nearest right glove to the flame / cigarette (cm)
  camera    Camera_animated's largest turn off frame 0 (deg): the light-ups must not tilt the view
"""
import argparse
import math
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build  # noqa: E402
import choreo  # noqa: E402
import lab  # noqa: E402
import preview  # noqa: E402
import rigfk  # noqa: E402
import style_classic  # noqa: E402

BEND_WARN = 60.0
STOP_CMS, MOVE_CMS = 0.3, 20.0      # a dead stop: under 3 mm/s (a held hand drifts ~1 cm/s)
FLIP_DPS = 400.0
COVER_CM = 9.0
CLIPS = ["smoker_start", "smoker_start_b", "smoker_start_c", "smoker_start_zibbo", "smoker_start_surv"]
DT = 1.0 / build.RATE


def flame_local(G, clip):
    """The flame's middle in the lighter carrier's frame (1.2 cm up the flame from its root)."""
    if clip.startswith("smoker_start_zibbo"):
        return np.asarray(G["ZibboWick"], float) + np.array([0.0, 0.0, -0.012])
    if clip.startswith("smoker_start_surv"):
        return np.asarray(G["SurvJet"], float) + np.array([0.0, 0.0, -0.012])
    return style_classic.NOZZLE + np.array([0.0, 0.0, -0.012])


def ang(q):
    return math.degrees(2 * math.acos(min(1.0, abs(float(q[0])))))


def qdiff(a, b):
    return math.degrees(2 * math.acos(min(1.0, abs(float(np.dot(a, b))))))


class LightAudit:
    def __init__(self, spt, bundle, rig, G):
        self.rig, self.G = rig, G
        self.spt, self.bundle = spt, bundle
        self.scene = None

    def clip(self, name, values, chans):
        rig = self.rig
        if self.scene is None:
            self.scene = lab.Scene(self.spt, self.bundle, rig, chans)
        scene = self.scene
        scene.chans = chans
        idx = {(p, a): ix for p, a, ix in chans}
        act = lambda f, path: values[f, idx[(path, "active")][0]] > 0.5
        n = len(values)
        pose = rigfk.Pose(rig.rest, rig.parent, chans, values)
        cam = rig.find("Camera_animated")
        palms = {s: rig.find(f"Base Human{s}Palm") for s in "LR"}
        thumbs = {s: [rig.find(f"Base Human{s}Digit1{j}") for j in (1, 2, 3)] for s in "LR"}
        fl_local = flame_local(self.G, name)
        lab_ = scene.label
        side_of = np.array([l[0] if l[0] in "LR" else "-" for l in lab_])
        out = []

        # --- thumbs
        lighter_out = [f for f in range(n) if act(f, choreo.LIGHTER)]
        out.append("  thumbs (curl about the hinge, deg; lighter out %.2f..%.2f s)" % (
            lighter_out[0] * DT if lighter_out else 0, lighter_out[-1] * DT if lighter_out else 0))
        for s in "LR":
            frames_ = lighter_out if s == "L" else list(range(n))
            parts = []
            for j, p in enumerate(thumbs[s], start=1):
                if (p, 2) not in idx:
                    continue
                curls = np.array([choreo.z_angle(pose.local(f, p)[1]) for f in frames_])
                if j == 1:
                    rq = rig.rest[p][1]
                    turn = np.array([qdiff(pose.local(f, p)[1], rq) for f in frames_])
                    k = int(np.argmax(turn))
                    parts.append(f"base turn off rest max {turn[k]:.0f} at {frames_[k] * DT:.2f}s")
                    continue
                k = int(np.argmax(np.abs(curls)))
                over = int(np.sum(np.abs(curls) > BEND_WARN))
                parts.append(f"j{j} {curls.min():.0f}..{curls.max():.0f} (worst {curls[k]:.0f} at {frames_[k] * DT:.2f}s, "
                             f"{over} frames > {BEND_WARN:.0f})")
            out.append(f"    {s}: " + "; ".join(parts))

        # --- motion (camera frame)
        def series(get):
            return np.array([rig.to_cam(get(f)) for f in range(n)])
        tracks = {f"{s} palm": series(lambda f, s=s: pose.world(f, palms[s])[0]) for s in "LR"}
        tracks["lighter"] = series(lambda f: pose.world(f, choreo.LIGHTER_CARRIER)[0])
        rots = {f"{s} palm": [pose.world(f, palms[s])[1] for f in range(n)] for s in "LR"}
        rots["lighter"] = [pose.world(f, choreo.LIGHTER_CARRIER)[1] for f in range(n)]
        out.append("  motion (cm/s; jump = the largest one-frame change of the velocity vector)")
        # on screen: in front of the camera, inside the view cone at FOV 65 / 21:9 plus a margin (a palm a little below the
        # frame still shows its fingers or the lighter)
        seen = {k: np.array([P[f][2] > 0.05 and abs(P[f][1]) < P[f][2] * 0.85 and abs(P[f][0]) < P[f][2] * 1.7 for f in range(n)])
                for k, P in tracks.items()}
        seen["lighter"] &= np.array([act(f, choreo.LIGHTER) for f in range(n)])
        seen["L palm"] = seen["L palm"] | seen["lighter"]
        for k, P in tracks.items():
            V = np.diff(P, axis=0) / DT * 100
            sp = np.linalg.norm(V, axis=1)
            dv = np.linalg.norm(np.diff(V, axis=0), axis=1)
            vis = seen[k]
            jumps = [(float(dv[f]), (f + 1) * DT) for f in range(len(dv)) if vis[f + 1]]
            jumps.sort(reverse=True)
            stops = []
            f = 0
            while f < len(sp):
                if sp[f] < STOP_CMS and vis[f]:
                    g = f
                    while g + 1 < len(sp) and sp[g + 1] < STOP_CMS:
                        g += 1
                    w = int(0.25 / DT)
                    before = sp[max(0, f - w):f]
                    after = sp[g + 1:g + 1 + w]
                    if g - f + 1 >= 3 and len(before) and len(after) and before.max() > MOVE_CMS and after.max() > MOVE_CMS:
                        stops.append(f"{f * DT:.2f}-{(g + 1) * DT:.2f}s")
                    f = g + 1
                else:
                    f += 1
            turn = [qdiff(rots[k][f], rots[k][f + 1]) / DT for f in range(n - 1)]
            vturn = [(t, (f + 1) * DT) for f, t in enumerate(turn) if vis[f + 1]]
            vturn.sort(reverse=True)
            flips = [f"{t:.0f} at {tt:.2f}s" for t, tt in vturn[:3] if t > FLIP_DPS]
            out.append(f"    {k}: peak {sp[vis[1:]].max() if vis[1:].any() else 0:.0f}; jumps "
                       f"{', '.join(f'{a:.0f} at {b:.2f}s' for a, b in jumps[:3])}; stops {stops or 'none'}; "
                       f"fastest turn {vturn[0][0]:.0f} deg/s at {vturn[0][1]:.2f}s" + (f"; FLIPS {flips}" if flips else ""))

        # --- flame, tip, cover
        lit = [f for f in range(n) if act(f, choreo.FLAME) and act(f, choreo.LIGHTER)]
        if lit:
            rows = []
            dirs = []
            for az in range(0, 360, 15):
                for el in (-15, 0, 15, 30):      # the band round the flame (nothing shields it from above)
                    a, e = math.radians(az), math.radians(el)
                    dirs.append(np.array([math.cos(e) * math.cos(a), math.sin(e), math.cos(e) * math.sin(a)]))
            dirs = np.array(dirs)
            for f in lit[::2]:
                _, verts, props = scene.evaluate(values[f])
                Vc = np.array([rig.to_cam(v) for v in verts[::3]])
                sides = side_of[::3]
                lp, lr, _ = props["lighter"]
                flame = rig.to_cam(lp + rigfk.qrot(lr, fl_local))
                cp, cr, _ = props["cigarette"]
                tip = rig.to_cam(choreo.cig_point(cp, cr, (0, 0, style_classic.LIT)))
                filt = rig.to_cam(choreo.cig_point(cp, cr, (0, 0, 0.0)))
                face = -flame / np.linalg.norm(flame)
                exposed = dirs[dirs @ face < 0.3]
                cover = {}
                for s in "LR":
                    P = Vc[sides == s] - flame
                    d = np.linalg.norm(P, axis=1)
                    P, d = P[(d > 0.008) & (d < COVER_CM / 100)], d[(d > 0.008) & (d < COVER_CM / 100)]
                    if len(P) == 0:
                        cover[s] = np.zeros(len(exposed), bool)
                        continue
                    u = P / d[:, None]
                    # a direction is blocked if glove skin lies within 9 deg of it
                    cover[s] = (exposed @ u.T).max(axis=1) > math.cos(math.radians(9))
                R = Vc[sides == "R"]
                d_flame_R = float(np.min(np.linalg.norm(R - flame, axis=1))) * 100
                seg = lambda p, a, b: np.linalg.norm(p - (a + np.clip(((p - a) @ (b - a)) / np.dot(b - a, b - a), 0, 1)[:, None] * (b - a)), axis=1)
                d_cig_R = float(np.min(seg(R, filt, tip))) * 100 - 0.39
                L = Vc[sides == "L"]
                d_flame_L = float(np.min(np.linalg.norm(L - flame, axis=1))) * 100
                # the two gloves (skin to skin; < ~0.3 cm with both meshes this close means they pass into each other)
                near_ = L[np.linalg.norm(L - flame, axis=1) < 0.12]
                near_r = R[np.linalg.norm(R - flame, axis=1) < 0.12]
                d_hands = float(np.min(np.linalg.norm(near_[:, None, :] - near_r[None, :, :], axis=2))) * 100 if len(near_) and len(near_r) else 99.0

                def hidden(target, s):
                    P = Vc[sides == s]
                    P = P[(P[:, 2] > 0.02) & (np.linalg.norm(P, axis=1) < np.linalg.norm(target) - 0.003)]
                    if len(P) == 0:
                        return 0.0
                    td = target / np.linalg.norm(target)
                    a_ = np.degrees(np.arccos(np.clip((P / np.linalg.norm(P, axis=1)[:, None]) @ td, -1, 1)))
                    return max(0.0, 3.0 - float(a_.min()))
                rows.append(dict(t=f * DT, gap=float(np.linalg.norm(flame - tip)) * 100,
                                 hidL=max(hidden(flame, "L"), hidden(tip, "L")), hidR=max(hidden(flame, "R"), hidden(tip, "R")),
                                 cR=float(cover["R"].mean()), cL=float(cover["L"].mean()), cB=float((cover["R"] | cover["L"]).mean()),
                                 dfR=d_flame_R, dcR=d_cig_R, dfL=d_flame_L, dh=d_hands))
            mid = [r for r in rows if r["gap"] < 1.5] or rows
            avg = lambda k, rr=mid: sum(r[k] for r in rr) / len(rr)
            out.append(f"  flame lit {lit[0] * DT:.2f}..{lit[-1] * DT:.2f}s; at the tip (flame-tip < 1.5 cm) {len(mid)} of {len(rows)} sampled frames")
            out.append(f"    flame to tip min {min(r['gap'] for r in rows):.1f} cm; hidden by L {max(r['hidL'] for r in rows):.1f} deg, "
                       f"by R {max(r['hidR'] for r in rows):.1f} deg (3 deg cone)")
            out.append(f"    wind cover at the tip: right {avg('cR'):.0%}, left {avg('cL'):.0%}, both {avg('cB'):.0%}; right glove to flame "
                       f"{min(r['dfR'] for r in mid):.1f}..{max(r['dfR'] for r in mid):.1f} cm, to cigarette min {min(r['dcR'] for r in rows):.1f} cm; "
                       f"left glove to flame min {min(r['dfL'] for r in rows):.1f} cm; gloves skin to skin min {min(r['dh'] for r in rows):.1f} cm")
        # --- camera
        if (cam, 2) in idx:
            q0 = pose.local(0, cam)[1]
            worst = max(qdiff(q0, pose.local(f, cam)[1]) for f in range(n))
            out.append(f"  camera: largest turn off frame 0 {worst:.1f} deg")
        return out


def run(spt, bundle, rig, G, chans, built, path, only=None):
    audit = LightAudit(spt, bundle, rig, G)
    lines = [__doc__.strip().splitlines()[0], ""]
    for name in only or CLIPS + [c + "_goldencig" for c in CLIPS]:
        if name not in built:
            continue
        values = built[name][0]
        print(f"  light audit {name}", flush=True)
        lines += [f"{name} ({(len(values) - 1) * DT:.2f} s)"] + audit.clip(name, values, chans[name]) + [""]
        with open(path, "w") as fh:
            fh.write("\n".join(lines) + "\n")
    print(f"light audit written to {path}", flush=True)


def main():
    import json

    import UnityPy
    import cliplib
    from author import BASE
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    ap.add_argument("--bundle", required=True)
    ap.add_argument("--art", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--only")
    args = ap.parse_args()
    with open(os.path.join(args.art, "tools.json")) as fh:
        G = json.load(fh)
    rest, parent = rigfk.load_rig(args.spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    env = UnityPy.load(args.bundle)
    objs = {o.read_typetree()["m_Name"]: o for o in env.objects if o.type.name == "AnimationClip"}
    chans, built = {}, {}
    names = args.only.split(",") if args.only else CLIPS
    for name in set(names) | {"smoker_smoke_1"}:
        t = objs[name].read_typetree()
        chans[name] = cliplib.channels(t, paths)
        built[name] = (cliplib.decode(t)[1], t["m_Events"])
    ref = rigfk.Pose(rest, parent, chans["smoker_smoke_1"], built["smoker_smoke_1"][0].copy())
    rig = choreo.Rig(rest, parent, ref, 0)
    run(args.spt, BASE, rig, G, chans, built, args.out, names)


if __name__ == "__main__":
    main()
