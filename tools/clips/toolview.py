"""The ignition tools in clip previews: tools/art's OBJs (the same meshes the game builds, ToolArt.cs) assembled on the
lighter carrier and posed by the clip's timeline (lid, cap)."""
import math
import os

import numpy as np

import preview

COLOURS = {
    "zibbo_case": {"sub0": (0.55, 0.3, 0.16)}, "zibbo_chimney": {"sub0": (0.72, 0.72, 0.74)}, "zibbo_wheel": {"sub0": (0.6, 0.6, 0.62)},
    "zibbo_lid": {"sub0": (0.3, 0.3, 0.32)},
    "surv_body": {"sub0": (0.85, 0.38, 0.1), "sub1": (0.62, 0.62, 0.64)}, "surv_wheel": {"sub0": (0.6, 0.6, 0.62)},
    "surv_cap": {"sub0": (0.85, 0.38, 0.1)},
}


def load_obj(path):
    v, groups, g = [], {}, "sub0"
    for line in open(path):
        p = line.split()
        if not p:
            continue
        if p[0] == "v":
            v.append([float(x) for x in p[1:4]])
        elif p[0] == "g":
            g = p[1]
        elif p[0] == "f":
            groups.setdefault(g, []).append([int(x.split("/")[0]) - 1 for x in p[1:4]])
    return np.array(v), {k: np.array(t) for k, t in groups.items()}


def ry(deg):
    a = math.radians(deg)
    return np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])


def rz(deg):
    a = math.radians(deg)
    return np.array([[math.cos(a), -math.sin(a), 0], [math.sin(a), math.cos(a), 0], [0, 0, 1]])


class ToolView:
    def __init__(self, art_dir, G):
        self.G = G
        self.meshes = {n: load_obj(os.path.join(art_dir, n + ".obj")) for n in COLOURS}

    def _part(self, name, R=np.eye(3), T=(0, 0, 0), tint=None):
        v, groups = self.meshes[name]
        w = v @ R.T + np.asarray(T, float)
        out = []
        for g, tris in groups.items():
            col = COLOURS[name].get(g)
            if col is None:
                continue
            out.append((w, tris, np.asarray(tint if tint is not None else col, float)))
        return out

    def tool_parts(self, tool, tl, t):
        """The tool's parts in its own frame at clip time t."""
        G = self.G
        if tool == "zibbo":
            return (self._part("zibbo_case") + self._part("zibbo_chimney") + self._part("zibbo_wheel", T=G["ZibboWheel"])
                    + self._part("zibbo_lid", ry(tl.at("Lid", "ry", t)), G["ZibboHinge"]))
        if tool == "surv":
            R = ry(tl.at("Cap", "ry", t)) @ rz(tl.at("Cap", "rz", t))
            T = (tl.at("Cap", "tx", t), 0.0, G["SurvBodyTop"] + tl.at("Cap", "tz", t))
            return self._part("surv_body") + self._part("surv_wheel", T=G["SurvWheel"]) + self._part("surv_cap", R, T)
        return []

    def items(self, tool, tl, t, lighter_world, right_palm_world, show_tool, flame_on, up):
        """(verts, tris, colours) in the prefab root frame: the tool on the lighter carrier and a flame marker at its wick when
        the clip's flame flag is on."""
        out = []
        if show_tool:
            m = preview.trs(*lighter_world)
            for w, tris, col in self.tool_parts(tool, tl, t):
                out.append(((m[:3, :3] @ w.T).T + m[:3, 3], tris, np.tile(col, (len(tris), 1))))
            wick = {"zibbo": "ZibboWick", "surv": "SurvWick"}.get(tool)
            if flame_on and wick:
                out.append(flame_marker(m[:3, :3] @ self.G[wick] + m[:3, 3], up, 0.03))
        return out


def flame_marker(base, up, height=0.022, width=0.008):
    """A small upright flame shape (two crossed triangles) at a root-frame point, for previews."""
    up = np.asarray(up, float) / np.linalg.norm(up)
    a = np.cross(up, [0.0, 0.0, 1.0])
    a /= np.linalg.norm(a)
    b = np.cross(up, a)
    v = np.array([base - a * width / 2, base + a * width / 2, base + up * height, base - b * width / 2, base + b * width / 2])
    tris = np.array([[0, 1, 2], [3, 4, 2], [1, 0, 2], [4, 3, 2]])
    return v, tris, np.tile((1.0, 0.72, 0.2), (4, 1))
