"""The first-person hands rig of the snack prefab Smoker borrows, and forward kinematics over it.

Facts checked on this rig (EFT 0.16.9, item_food_snacker_beef_container.bundle):
- finger bones point along local -X; +Z rotation curls a finger toward the palm (both hands);
- the clips' palms sit exactly on weapon_R/L_IK_marker in every frame, and in game the IK weights
  are 1 while smoking, so the real palms land on the markers (measured: 0.0 cm, 0.0 deg).
FK here ignores the game's FOV squash (Ribcage/HandsHierarchy localScale (1,1,s)); that squash is
applied to hands and props alike, so relative placement is unaffected.
"""
import math
import zlib

import numpy as np
import UnityPy

PREFAB = "EscapeFromTarkov_Data/StreamingAssets/Windows/assets/content/weapons/usable_items/" \
         "item_food_snacker_beef/item_food_snacker_beef_container.bundle"
ROOT = "item_food_snacker_beef.generated"


def load_rig(spt_root):
    env = UnityPy.load(f"{spt_root}/{PREFAB}")
    tf, go = {}, {}
    for o in env.objects:
        if o.type.name == "Transform":
            tf[o.path_id] = o.read_typetree()
        elif o.type.name == "GameObject":
            go[o.path_id] = o.read_typetree()["m_Name"]
    name = lambda t: go[t["m_GameObject"]["m_PathID"]]
    root = next(pid for pid, t in tf.items() if t["m_Father"]["m_PathID"] == 0 and name(t) == ROOT)
    rest, parent = {}, {}

    def walk(pid, path):
        for c in tf[pid]["m_Children"]:
            t = tf[c["m_PathID"]]
            p = f"{path}/{name(t)}" if path else name(t)
            v = lambda d, ks: np.array([d[k] for k in ks], float)
            rest[p] = (v(t["m_LocalPosition"], "xyz"), v(t["m_LocalRotation"], "xyzw"), v(t["m_LocalScale"], "xyz"))
            parent[p] = path or None
            walk(c["m_PathID"], p)

    walk(root, "")
    return rest, parent


def crc_paths(rest, extra=()):
    paths = {zlib.crc32(p.encode()): p for p in rest}
    for p in extra:
        paths[zlib.crc32(p.encode())] = p
    return paths


def qmul(a, b):
    x1, y1, z1, w1 = a
    x2, y2, z2, w2 = b
    return np.array([w1 * x2 + x1 * w2 + y1 * z2 - z1 * y2, w1 * y2 - x1 * z2 + y1 * w2 + z1 * x2,
                     w1 * z2 + x1 * y2 - y1 * x2 + z1 * w2, w1 * w2 - x1 * x2 - y1 * y2 - z1 * z2])


def qrot(q, v):
    u, w = q[:3], q[3]
    return 2 * np.dot(u, v) * u + (w * w - np.dot(u, u)) * v + 2 * w * np.cross(u, v)


def qaxis(axis, deg):
    a = np.array(axis, float) / np.linalg.norm(axis)
    r = math.radians(deg) / 2
    return np.array([*(a * math.sin(r)), math.cos(r)])


def qnorm(q):
    return q / np.linalg.norm(q)


class Pose:
    """Per-frame world transforms (relative to the animator root) from a clip's sampled values."""

    def __init__(self, rest, parent, chans, values):
        self.rest, self.parent, self.values = rest, parent, values
        self.idx = {(p, a): ix for p, a, ix in chans}

    def local(self, f, p):
        T, R, S = self.rest[p]
        if (p, 1) in self.idx:
            T = self.values[f, self.idx[(p, 1)]]
        if (p, 2) in self.idx:
            R = qnorm(self.values[f, self.idx[(p, 2)]])
        if (p, 3) in self.idx:
            S = self.values[f, self.idx[(p, 3)]]
        return T, R, S

    def world(self, f, p, cache=None):
        cache = {} if cache is None else cache
        if p in cache:
            return cache[p]
        T, R, S = self.local(f, p)
        par = self.parent[p]
        if par is None:
            res = (T, R, S)
        else:
            PT, PR, PS = self.world(f, par, cache)
            res = (PT + qrot(PR, PS * T), qmul(PR, R), PS * S)
        cache[p] = res
        return res

    def point(self, f, p, local_offset):
        T, R, S = self.world(f, p)
        return T + qrot(R, S * np.asarray(local_offset, float))


def find(rest, bone):
    return next(p for p in rest if p.split("/")[-1] == bone)
