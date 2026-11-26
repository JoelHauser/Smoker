"""The ignition tools as the game will show them: the parts tools/art/gameart.py cut from the game's own models (with
the local game's diffuse maps, for previews), posed exactly as ToolLook/SmokeEvents pose them from a clip's timeline:

  Zibbo   Lid.ry (deg about the lighter's +y, at the hinge), Wheel.ry (deg about +y, at the axle)
  SurvL   Cap.ry (deg about +y, at the cap hinge)
  box     Tray.tx (m along +x)
  card    Slot.vis (the match still in its blister), Slot.tx (m along +x: slid out by its tail before the pick),
          Slot.ty (m along y: pressed out through the back, -y), Slot.rz (deg: tilted, its tail levered out), Flap.rx (deg: the torn seal over it, about its hinge)

and the held match (classic: a stick on the game's matchbox texture; hunting: the game's own storm match) on the right
hand's grip.
"""
import math
import os

import numpy as np
from PIL import Image


TEXTURE = {"zibbo": "lighters_d", "gold": "lighters_d_gold", "surv": "item_barter_flammable_survlighter_D", "match": "matches_d",
           "hunt": ("item_barter_flammable_huntermatches_plastic_D", "item_barter_flammable_huntermatches_D")}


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


def rx(deg):
    """About +x, as Unity's Quaternion.AngleAxis(deg, Vector3.right) maps the same coordinates."""
    a = math.radians(deg)
    return np.array([[1, 0, 0], [0, math.cos(a), -math.sin(a)], [0, math.sin(a), math.cos(a)]])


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

    def available(self):
        return bool(self.parts)

    def _item(self, tool, part, R, T, tex_name, sub=None):
        v, n, uv, subs = self.parts[(tool, part)]
        out = []
        for k, (g, tris) in enumerate(sorted(subs.items())):
            if len(tris) == 0 or (sub is not None and k != sub):
                continue
            name = tex_name[k] if isinstance(tex_name, tuple) else tex_name
            # the obj's vertices are in the tool frame already (pivot added back): pose about the pivot
            out.append({"v": v @ R.T + T, "t": tris, "uv": uv, "tex": self.tex.get(name), "n": n @ R.T,
                        "color": (0.9, 0.9, 0.95) if k == 0 and tool == "hunt" else (1, 1, 1), "spec": 0.35 if tool in ("zibbo", "gold") else 0.12})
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
        elif tool == "match":
            items += self._item("match", "sleeve", I, Z, TEXTURE["match"])
            items += self._item("match", "tray", I, np.array([state.get("Tray.tx", 0.0), 0, 0]), TEXTURE["match"])
        elif tool == "hunt":
            items += self._item("hunt", "card", I, Z, TEXTURE["hunt"])
            if ("hunt", "flap") in self.parts:
                # the torn seal over the taken match, turned about its hinge (negative: up out of the back)
                items += self._item("hunt", "flap", *about(G["HuntFlapHinge"], rx(state.get("Flap.rx", 0.0))), TEXTURE["hunt"])
            if state.get("Slot.vis", 1.0) > 0.5:
                # turned about +z (the tail levered out, the head end still in the slot), then moved: as Unity places it
                items += self._item("hunt", "slot", rz(state.get("Slot.rz", 0.0)),
                                    np.array([state.get("Slot.tx", 0.0), state.get("Slot.ty", 0.0), 0]), TEXTURE["hunt"])
        return items

    def match_items(self, hunt, spent=0.0):
        """The held match in its own frame (tail at the origin, along +z)."""
        tool = "hunt" if hunt else "match"
        tex = "item_barter_flammable_huntermatches_D" if hunt else "matches_d"
        v, n, uv, subs = self.parts[(tool, "heldmatch")]
        char = np.array([1, 1, 1]) * (1 - spent) + np.array([0.18, 0.16, 0.15]) * spent
        return [{"v": v, "t": t, "uv": uv, "tex": self.tex.get(tex), "n": n, "spec": 0.1, "color": char if k == 1 else (1, 1, 1)}
                for k, (g, t) in enumerate(sorted(subs.items())) if len(t)]


def transform(items, R, T):
    out = []
    for it in items:
        d = dict(it)
        d["v"] = it["v"] @ R.T + T
        if it.get("n") is not None:
            d["n"] = it["n"] @ R.T
        out.append(d)
    return out

