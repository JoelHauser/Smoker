"""Where a clip's important things land on the first-person screen (author.py --framing FILE).

Joel, 2026-11-27: "players looking straight ahead should see the important actions without freelook". This measures,
for every clip the build writes, the screen height of the cigarette's lit tip, its middle, both palms and the highest
fingertip, at FOV 50 / 65 / 75 (each with the game's FOV squash of the hands prefab: RibcageScaleCurrent 1 / 0.79 /
0.65 along its local Z), and how much of the right hand sits in the middle of the view (the box the crosshair and what
the player aims at live in). Heights are fractions of the screen from the TOP (0 top edge, 1 bottom edge, >1 off the
bottom): vertical FOV, so the same at any aspect. The centre box is checked at 21:9 (the widest common aspect: hands
are closest to the middle there) and the side cut at 16:9 (the narrowest).

The camera is the game's normal FP camera (Camera_animated of the reference frame, no head dip): framing is never
solved by tilting it.
"""
import math

import numpy as np

import choreo
import preview
import rigfk

FOVS = {50.0: 1.0, 65.0: 0.79, 75.0: 0.65}
WIDE, NARROW = 21 / 9, 16 / 9
CENTRE = (0.13, 0.16)        # half-width (of the screen width at 21:9) and half-height of the middle box


class View:
    def __init__(self, rig):
        self.rig = rig
        T, R, _ = rig.ref.world(rig.f0, rig.find("Camera_animated"))
        self.T, self.m = np.asarray(T, float), preview.q2m(R)
        self.axes = rig.cam_axes

    def cam(self, p_root, squash):
        s = np.array([1.0, 1.0, squash])
        cam_pos = self.T * s + self.m @ preview.CAMERA_SHIFT
        return self.axes.T @ (np.asarray(p_root, float) * s - cam_pos)

    def screen(self, p_root, fov, aspect=WIDE):
        c = self.cam(p_root, FOVS[fov])
        th = math.tan(math.radians(fov) / 2)
        z = max(c[2], 1e-3)
        return 0.5 + c[0] / (z * th * aspect) / 2, 0.5 - c[1] / (z * th) / 2


def points(rig, style, frame, t):
    """Root-frame points of interest at clip time t (None where the thing isn't shown)."""
    hands, props, flags, _ = frame(t)
    out = {}
    for side in ("R", "L"):
        if side in hands:
            h = hands[side]
            out[side + " palm"] = rig.to_root(h.pos)
            pts = style.hand_points_cam(side, h, step=1.0)
            out[side + " hand"] = [rig.to_root(p) for p in pts]
    cig = props.get("cigarette")
    if cig is not None and flags.get("cigarette", True):
        if cig[0] == "hand" and cig[1] in hands:
            h = hands[cig[1]]
            pos, rot = choreo.attach(rig, rig.to_root(h.pos), choreo.palm_rotation(rig, h.fingers, h.palmar), *cig[2])
        elif cig[0] == "pose":
            pos, rot = cig[1], cig[2]
        else:
            pos = None
        if pos is not None:
            out["tip"] = choreo.cig_point(pos, rot, (0, 0, 0.0825))
            out["middle"] = choreo.cig_point(pos, rot, (0, 0, 0.041))
    return out


def summarise(view, rig, style, frame, length, step=0.1, windows=None):
    """Per window (name, t0, t1): the HIGHEST each thing gets (min fraction from the top) at each FOV, and the worst centre
    intrusion of the right hand (share of its points inside the middle box at 21:9)."""
    windows = windows or [("whole", 0.0, length)]
    rows = []
    for name, a, b in windows:
        ts = np.arange(a, b + 1e-6, step)
        best = {}
        centre = 0.0
        side_cut = 0.0
        for t in ts:
            p = points(rig, style, frame, float(t))
            for k in ("tip", "middle", "R palm", "L palm"):
                if k in p:
                    for fov in FOVS:
                        y = view.screen(p[k], fov)[1]
                        best[(k, fov)] = min(best.get((k, fov), 9.0), y)
            if "R hand" in p:
                ys = [view.screen(q, 65.0) for q in p["R hand"]]
                inside = sum(1 for x, y in ys if abs(x - 0.5) < CENTRE[0] and abs(y - 0.5) < CENTRE[1]) / len(ys)
                centre = max(centre, inside)
                xs = [view.screen(q, 65.0, NARROW)[0] for q in p["R hand"]]
                side_cut = max(side_cut, sum(1 for x in xs if x > 1.0) / len(xs))
            for k in ("R hand", "L hand"):
                if k in p:
                    top = min(view.screen(q, 65.0)[1] for q in p[k])
                    best[(k + " top", 65.0)] = min(best.get((k + " top", 65.0), 9.0), top)
        rows.append((name, a, b, best, centre, side_cut))
    return rows


def fmt(rows):
    lines = []
    for name, a, b, best, centre, side_cut in rows:
        parts = []
        for k in ("tip", "middle", "R palm", "L palm"):
            vals = [best.get((k, f)) for f in FOVS]
            if vals[0] is not None:
                parts.append(f"{k} " + "/".join(f"{v:.2f}" for v in vals))
        for k in ("R hand top", "L hand top"):
            if (k, 65.0) in best:
                parts.append(f"{k} {best[(k, 65.0)]:.2f}")
        parts.append(f"R in centre {centre * 100:.0f}%")
        if side_cut:
            parts.append(f"R off right edge 16:9 {side_cut * 100:.0f}%")
        lines.append(f"  {name:<14} {a:5.2f}-{b:5.2f}  " + "; ".join(parts))
    return lines


def report(rig, style, plan, path, golden_mod=None):
    """Write the framing of every planned clip to `path` (heights from the top at FOV 50/65/75; lower is higher on screen)."""
    view = View(rig)
    out = ["framing: highest point reached, fraction of the screen from the TOP at FOV 50/65/75 (0 top, 1 bottom edge)",
           f"centre box +-{CENTRE[0]:.2f} wide (21:9) x +-{CENTRE[1]:.2f} high; FOV squash {FOVS}", ""]
    for name, (_, clip) in plan.items():
        length, frame = clip[0], clip[1]
        windows = None
        if name.startswith("smoker_smoke"):
            table = style.segments if name == "smoker_smoke_1" else style.grip_segments.get(name.rsplit("_", 1)[-1], [])
            windows = [(n, a, b) for n, a, b in table if n != "pad"]
        elif name.endswith("_goldencig") and golden_mod is not None:
            g = golden_mod
            at = g.GOLD_AT
            windows = [("before", 0.0, at), ("show", at + g.REGRAB, at + g.TURN_BACK), ("read", at + g.READ_IN, at + g.READ_OUT),
                       ("twirl", at + g.TWIRL0, at + g.TWIRL1), ("after", at + g.LENGTH, length)]
        elif name.startswith("smoker_start"):
            windows = [("raise", 0.0, 1.0), ("approach", 1.0, 1.45), ("light", 1.45, 3.4), ("after", 3.4, length)]
        elif name.startswith("smoker_flick"):
            windows = [("wind-up", 0.0, 1.2), ("down", 1.2, length)]
        out.append(f"{name} ({length:.2f} s)")
        out += fmt(summarise(view, rig, style, frame, length, windows=windows))
        kinds = {"smoker_flick": 0, "smoker_flick_b": 1, "smoker_flick_c": 2}
        if name in kinds and kinds[name] in getattr(style, "releases", {}):
            t = style.releases[kinds[name]] - 1.0 / 30.0
            p = points(rig, style, frame, t)
            if "tip" in p:
                out.append(f"  release at {t + 1 / 30:.2f} s: tip " + "/".join(f"{view.screen(p['tip'], f)[1]:.2f}" for f in FOVS))
    with open(path, "w") as fh:
        fh.write("\n".join(out) + "\n")
    print(f"framing written to {path}", flush=True)
