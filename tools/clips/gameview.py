"""The ignition tools as the game will show them: the parts tools/art/gameart.py cut from the game's own models (with
the local game's diffuse maps, for previews), posed exactly as ToolLook/SmokeEvents pose them from a clip's timeline:

  Zibbo   Lid.ry (deg about the lighter's +y, at the hinge), Wheel.ry (deg about +y, at the axle)
  SurvL   Cap.ry (deg about +y, at the cap hinge), Lever.tx (m along +x)
"""
import math
import os

import numpy as np
from PIL import Image


TEXTURE = {"zibbo": "lighters_d", "gold": "lighters_d_gold", "surv": "item_barter_flammable_survlighter_D"}


def load_obj(path):
    v, n, uv, subs, cur = [], [], [], {}, "sub0"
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
            cur = p[1]
            subs.setdefault(cur, [])
        elif p[0] == "f":
            subs.setdefault(cur, []).append([int(x.split("/")[0]) - 1 for x in p[1:4]])
    return np.array(v), np.array(n), np.array(uv), {k: np.array(t, int).reshape(-1, 3) for k, t in subs.items()}


def ry(deg):
    a = math.radians(deg)
    return np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])


def rz(deg):
    """About +z, as Unity's Quaternion.AngleAxis(deg, Vector3.forward)."""
    a = math.radians(deg)
    return np.array([[math.cos(a), -math.sin(a), 0], [math.sin(a), math.cos(a), 0], [0, 0, 1]])


class GameTools:
    def __init__(self, art_dir, G):
        self.G = G
        self.dir = art_dir
        self.parts = {}
        for f in os.listdir(art_dir):
            if f.startswith("game_") and f.endswith(".obj"):
                tool, part = f[5:-4].split("_", 1)
                self.parts[(tool, part)] = load_obj(os.path.join(art_dir, f))
        self.tex = {}
        for key, names in TEXTURE.items():
            tool = "zibbo" if key == "gold" else key
            for name in (names if isinstance(names, tuple) else (names,)):
                p = os.path.join(art_dir, f"game_{tool}_{name}.png")
                if os.path.exists(p):
                    self.tex[name] = np.asarray(Image.open(p).convert("RGB"), float) / 255

    def _item(self, tool, part, R, T, tex_name, sub=None):
        v, n, uv, subs = self.parts[(tool, part)]
        out = []
        for k, (g, tris) in enumerate(sorted(subs.items())):
            if len(tris) == 0 or (sub is not None and k != sub):
                continue
            name = tex_name[k] if isinstance(tex_name, tuple) else tex_name
            # the obj's vertices are in the tool frame already (pivot added back): pose about the pivot
            out.append({"v": v @ R.T + T, "t": tris, "uv": uv, "tex": self.tex.get(name), "n": n @ R.T,
                        "color": (1, 1, 1), "spec": 0.35 if tool in ("zibbo", "gold") else 0.12})
        return out

    def posed(self, tool, state, gold=False):
        """Parts in the tool's frame at a timeline state {"Lid.ry": .., ...}: a list of raster items."""
        G = self.G
        I = np.eye(3)
        Z = np.zeros(3)
        items = []

        def about(pivot, R):
            # obj vertices are absolute (pivot included): p' = pivot + R (p - pivot) = p R^T + (pivot - pivot R^T)
            pivot = np.asarray(pivot, float)
            return R, pivot - R @ pivot

        if tool == "zibbo":
            tex = "lighters_d_gold" if gold else "lighters_d"
            items += self._item("zibbo", "case", I, Z, tex)
            items += self._item("zibbo", "wheel", *about(G["ZibboWheel"], ry(state.get("Wheel.ry", 0.0))), tex)
            items += self._item("zibbo", "lid", *about(G["ZibboHinge"], ry(state.get("Lid.ry", 0.0))), tex)
        elif tool == "surv":
            tex = TEXTURE["surv"]
            items += self._item("surv", "body", I, Z, tex) + self._item("surv", "bail", I, Z, tex)
            items += self._item("surv", "cap", *about(G["SurvCapHinge"], ry(state.get("Cap.ry", 0.0))), tex)
            if ("surv", "lever") in self.parts:             # (the side lever, its own part since 2026-12-05: pressed in along +x)
                items += self._item("surv", "lever", I, np.array([state.get("Lever.tx", 0.0), 0.0, 0.0]), tex)
        return items
