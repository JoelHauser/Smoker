"""The cigars and boxes through the game's camera, with the game's own hands for scale:

    python tools/art/cigar_hands.py --spt H:/SPT4.1.X --bundle smoker.bundle --cigars .work/cigars --out .work/render/hands.png

Rows: the F12 preview's own default places (CigarPreview.Default), and a cigar where the hand holds the cigarette now. The hand is
the cigarette's pose, not a cigar's: it shows size, not a grip. Shading is raster.py's, not the game's.
"""
import argparse
import json
import math
import os
import re
import sys

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..", "..")
sys.path[:0] = [os.path.join(ROOT, "tools", "clips")]
import UnityPy  # noqa: E402
import cliplib  # noqa: E402
import preview as pv  # noqa: E402
import raster  # noqa: E402
import rigfk  # noqa: E402

ART = os.path.join(ROOT, "src", "Smoker.Client", "Cigars", "Art")
FOV = pv.FOV


def vec(name):
    """A Vector3 constant of the client's ArmedSmoke."""
    src = open(os.path.join(ROOT, "src", "Smoker.Client", "Armed", "ArmedSmoke.cs"), encoding="utf-8").read()
    return np.array([float(x) for x in re.search(name + r" = new Vector3\(([^)]*)\)", src)[1].replace("f", "").split(",")])


def grip(kind):
    """Its GripZ in SmokableProfile.cs."""
    src = open(os.path.join(ROOT, "src", "Smoker.Client", "Cigars", "SmokableProfile.cs"), encoding="utf-8").read()
    return float(re.search(r'Id = "' + kind + r'".*?GripZ = ([\d.]+)f', src, re.S)[1])


MOUTH, CORNER = vec("Mouth"), vec("CornerDir")


def rx(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])



def rz(d):
    c, s = math.cos(math.radians(d)), math.sin(math.radians(d))
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])


def aim(f):
    """Quaternion.LookRotation(f, up)."""
    f = np.asarray(f, float) / np.linalg.norm(f)
    x = np.cross([0.0, 1.0, 0.0], f)
    x /= np.linalg.norm(x)
    return np.stack([x, np.cross(f, x), f], axis=1)


_tex = {}


def tex(name):
    if name not in _tex:
        # box-filtered to about a screen pixel's worth: the rasteriser samples the nearest texel
        im = Image.open(os.path.join(ART, name + "_color.jpg")).convert("RGB")
        _tex[name] = np.asarray(im.reduce(max(1, im.width // 1024)), float) / 255
    return _tex[name]


def part(path, textures, R, T, tint=(1, 1, 1)):
    v, n, uv, groups, cur = [], [], [], [], None
    for line in open(path):
        p = line.split()
        if not p:
            continue
        if p[0] == "v":
            v.append([float(x) for x in p[1:4]])
        elif p[0] == "vn":
            n.append([float(x) for x in p[1:4]])
        elif p[0] == "vt":
            uv.append([float(x) for x in p[1:3]])
        elif p[0] == "g":
            cur = []
            groups.append(cur)
        elif p[0] == "f":
            cur.append([int(x.split("/")[0]) - 1 for x in p[1:4]])
    v, n, uv = np.array(v) @ R.T + T, np.array(n) @ R.T, np.array(uv)
    return [dict(v=v, n=n, uv=uv, t=np.array(t), tex=tex(name), color=tint if i == 0 else (1, 1, 1), spec=0.15)
            for i, (t, name) in enumerate(zip(groups, textures)) if t]


class Set:
    def __init__(self, folder):
        self.dir = folder
        self.J = json.load(open(os.path.join(folder, "cigars.json"), encoding="utf-8"))

    def cigar(self, kind, R, T, form=""):
        return part(os.path.join(self.dir, f"cigar_{kind}{form}.obj"), ["leaf", f"trim_{kind}"], R, T, self.J["cigars"][kind]["wrapper"])

    def box(self, name, R, T, lid, left, out=None):
        b = self.J["boxes"][name]
        items = part(os.path.join(self.dir, f"box_{name}_body.obj"), [f"box_{name}"], R, T)
        hinge = np.array(b["hinge"])
        items += part(os.path.join(self.dir, f"box_{name}_lid.obj"), [f"box_{name}"], R @ rx(lid), R @ hinge + T)
        for i in range(left):
            at, turn = np.array(b["slots"][i]), rz(b["rolls"][i])
            if out is not None and i == left - 1:
                e = b["extract"][int(out * (len(b["extract"]) - 1))]
                at, turn = np.array(e[:3]), rx(e[3])
            items += self.cigar(b["cigar"], R @ turn, R @ at + T, "_box")
        return items


def main():
    ap = argparse.ArgumentParser()
    for a in ("--spt", "--bundle", "--cigars", "--out"):
        ap.add_argument(a, required=True)
    ap.add_argument("--clip", default="smoker_smoke_1")
    ap.add_argument("--time", type=float, default=0.0)
    ap.add_argument("--find", action="store_true", help="only the cigarette's hand through the clip, to choose --time")
    args = ap.parse_args()
    s = Set(args.cigars)

    rest, parent = rigfk.load_rig(args.spt)
    extra = [pv.CIGARETTE_CARRIER + "/SmokerCigarette", pv.LIGHTER_CARRIER + "/SmokerLighter"]
    paths = rigfk.crc_paths(rest, extra=extra)
    tree = next(t for t in (o.read_typetree() for o in UnityPy.load(args.bundle).objects if o.type.name == "AnimationClip") if t["m_Name"] == args.clip)
    times, values = cliplib.decode(tree)
    chans = cliplib.channels(tree, paths)
    hands = pv.load_hands(args.spt, "hands_bear_tactical_long")
    parts = [p for p in pv.load_props(args.spt) if p[0] == "cigarette"]

    def scene(t, cigar):
        """The hands (and the cigarette, or a cigar in its place) in the camera's own axes."""
        f = min(int(round(t * 30)), len(times) - 1)
        pose, items = pv.frame_items(values, chans, rest, parent, f, hands, parts, lambda o, _: cigar is None)
        eye, axes = pv.camera(pose, f, rest)
        out = [dict(v=(v * pv.SQUASH - eye) @ axes, t=tri, color=col) for v, tri, col in items]
        if cigar:
            T, R, _ = pose.world(f, pv.CIGARETTE_CARRIER)
            m = pv.q2m(R)
            held = (T + m @ np.array([0, 0, pv.CIG_ANCHOR])) * pv.SQUASH          # where the fingers are, as drawn
            z = m[:, 2] * pv.SQUASH
            turn = axes.T @ aim(z)
            out += s.cigar(cigar, turn, (held - eye) @ axes - turn @ np.array([0, 0, grip(cigar)]), "_cut")
        return out

    def draw(items, label, size=(1032, 432)):
        return raster.render(items, np.zeros(3), np.eye(3), size=size, fov=FOV, label=label)

    if args.find:
        ts = np.linspace(0, times[-1], 24)
        raster.sheet([draw(scene(t, None), f"{t:.1f} s", (516, 216)) for t in ts], 4).save(args.out)
        return

    R, T = rx(-38), np.array([0, -0.11, 0.40])
    mouth = aim(CORNER)
    frames = []
    for b in s.J["boxes"]:
        n = len(s.J["boxes"][b]["slots"])
        frames += [draw(s.box(b, R, T, 0, n), f"{b}: shut, as the preview shows it"),
                   draw(s.box(b, R, T, 105, n), f"{b}: open, full"),
                   draw(s.box(b, R, T, 105, n - 2, 0.55), f"{b}: open, one on its way out")]
    for c in s.J["cigars"]:
        lip = s.J["cigars"][c]["lip"]
        frames += [draw(scene(args.time, c), f"{c}: in the cigarette's hand"),
                   draw(s.cigar(c, mouth, MOUTH - mouth @ np.array([0, 0, lip]), "_cut"), f"{c}: in the mouth")]
    frames.append(draw(scene(args.time, None), "the cigarette, same moment"))
    raster.sheet(frames, 3).save(args.out)


if __name__ == "__main__":
    main()
