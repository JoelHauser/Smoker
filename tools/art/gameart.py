"""The ignition tools' moving parts, cut from the game's own models.

    python -I tools/art/gameart.py --spt C:/HUH --art ART [--bin src/Smoker.Client/Generated/toolparts.bin]

The game's Zibbo and SurvL models are single static meshes, and not CPU-readable in game
(m_IsReadable false), so the client can't cut them at runtime. This reads them from the local install, splits each into
the parts that move (by connected component: the Zibbo's lid and wheel, the SurvL's cap, bail and lever), puts each part in the lighter carrier's frame (x across, y through, top = -z) with its pivot at the part's
origin and its rest pose closed (lid shut, cap on, bail folded), and keeps the original UVs, normals and
tangents. Textures and materials are NOT copied: the client takes the game's own materials from the item's prefab at
runtime (ToolLook / CigaretteVisuals.PreloadTools) and only builds meshes from this geometry.

Writes, into ART: tools.json (merged over the ToolArt.cs values: the points the clips aim at), game_<tool>_<part>.obj
(previews) and game_<tool>_<texture>.png (previews only: the local game's diffuse maps); and the runtime part file.
The part file is generated from the local install and is not committed (it is game geometry).
"""
import argparse
import json
import math
import os
import struct
import sys

import numpy as np
import UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

ITEMS = "EscapeFromTarkov_Data/StreamingAssets/Windows/assets/content/items/barter"
SOURCES = {
    "zibbo": ("lighters/lighters.bundle", "zibbo"),
    "surv": ("item_barter_flammable_survlighter/item_barter_flammable_survlighter.bundle", "item_barter_flammable_survlighter_LOD0"),
}
TEXTURES = {"zibbo": ["lighters_d", "lighters_d_gold"], "surv": ["item_barter_flammable_survlighter_D"]}


# --- reading -------------------------------------------------------------------------------------------------------
class Raw:
    def __init__(self, v, n, tg, uv, subs):
        self.v, self.n, self.tg, self.uv, self.subs = v, n, tg, uv, subs


def read_mesh(spt, tool):
    rel, name = SOURCES[tool]
    env = UnityPy.load(os.path.join(spt, ITEMS, rel))
    o = next(o for o in env.objects if o.type.name == "Mesh" and o.read().m_Name == name)
    h = MeshHandler(o.read())
    h.process()
    v = np.array(h.m_Vertices, float).reshape(-1, 3)
    n = np.array(h.m_Normals, float).reshape(len(v), -1)[:, :3]
    tg = np.array(h.m_Tangents, float).reshape(len(v), -1)[:, :4]
    uv = np.array(h.m_UV0, float).reshape(len(v), -1)[:, :2]
    idx = np.array(h.m_IndexBuffer, int)
    subs = []
    for sm in o.read_typetree()["m_SubMeshes"]:
        first = sm["firstByte"] // (2 if h.m_Use16BitIndices else 4)
        subs.append(idx[first:first + sm["indexCount"]].reshape(-1, 3))
    return Raw(v, n, tg, uv, subs)


def read_textures(spt, tool):
    rel = SOURCES[tool][0]
    files = [rel] + (["lighters/item_zibbo_gold.bundle"] if tool == "zibbo" else [])
    out = {}
    for f in files:
        env = UnityPy.load(os.path.join(spt, ITEMS, f))
        for o in env.objects:
            if o.type.name == "Texture2D":
                t = o.read()
                if t.m_Name in TEXTURES[tool]:
                    out[t.m_Name] = t.image.convert("RGB")
    return out


def components(raw, weld=1e-5):
    """Per-vertex component labels (vertices welded by position, so UV seams don't split a part)."""
    key = np.round(raw.v / weld).astype(np.int64)
    _, inv = np.unique(key, axis=0, return_inverse=True)
    inv = inv.ravel()
    parent = np.arange(inv.max() + 1)

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for t in raw.subs:
        for a, b, c in inv[t]:
            for x, y in ((a, b), (b, c)):
                rx, ry = find(x), find(y)
                if rx != ry:
                    parent[rx] = ry
    return np.array([find(inv[i]) for i in range(len(raw.v))])


# --- parts -----------------------------------------------------------------------------------------------------------
class Part:
    """A part: its triangles per submesh (indices into its own vertex arrays), vertices in the tool frame relative to
    `pivot` (the part's rest localPosition), rest pose = identity rotation at pivot."""

    def __init__(self, name, raw, tri_masks, M, offset, pivot, pre=None):
        self.name = name
        self.mats = list(range(len(raw.subs)))      # the game material slot each submesh draws with
        used = np.zeros(len(raw.v), bool)
        for t, m in zip(raw.subs, tri_masks):
            used[t[m].ravel()] = True
        remap = -np.ones(len(raw.v), int)
        remap[used] = np.arange(used.sum())
        self.subs = [remap[t[m]] for t, m in zip(raw.subs, tri_masks)]
        v, n, tg = raw.v[used], raw.n[used], raw.tg[used]
        if pre is not None:                       # a rigid move in the game frame first (close a lid, fold the bail)
            R0, p0 = pre
            v = (v - p0) @ R0.T + p0
            n = n @ R0.T
            tg = np.c_[tg[:, :3] @ R0.T, tg[:, 3]]
        self.v, self.n, self.tg, self.uv = to_tool(v, M, offset), normal_to_tool(n, M), np.c_[tangent_to_tool(tg[:, :3], M), tg[:, 3]], raw.uv[used]
        self.pivot = np.asarray(pivot, float)
        self.v = self.v - self.pivot
        # a mirror in M flips the winding and the bitangent sign; M here is always a proper rotation times a positive
        # scale, checked in to_tool

    def obj(self, path):
        with open(path, "w") as fh:
            for p, n, uv in zip(self.v + self.pivot, self.n, self.uv):
                fh.write(f"v {p[0]:.6f} {p[1]:.6f} {p[2]:.6f}\nvn {n[0]:.5f} {n[1]:.5f} {n[2]:.5f}\nvt {uv[0]:.5f} {uv[1]:.5f}\n")
            for s, t in enumerate(self.subs):
                fh.write(f"g sub{s}\n")
                for a, b, c in t:
                    fh.write(f"f {a + 1}/{a + 1}/{a + 1} {b + 1}/{b + 1}/{b + 1} {c + 1}/{c + 1}/{c + 1}\n")


def frame(axes, scale):
    """Game -> tool: rows are the tool axes in game coordinates (a proper rotation), times a per-tool-axis scale."""
    R = np.asarray(axes, float)
    assert abs(np.linalg.det(R) - 1) < 1e-6, "game->tool must be a rotation (no mirror)"
    return np.diag(scale) @ R


def to_tool(p, M, offset):
    return np.asarray(p, float) @ M.T - offset


def normal_to_tool(d, M):
    """Normals transform with the inverse transpose (row vectors: n @ M^-1)."""
    out = d @ np.linalg.inv(M)
    return out / (np.linalg.norm(out, axis=1, keepdims=True) + 1e-12)


def tangent_to_tool(d, M):
    """Tangents are directions along the surface: they transform with M."""
    out = d @ M.T
    return out / (np.linalg.norm(out, axis=1, keepdims=True) + 1e-12)


def rot_y(deg):
    a = math.radians(deg)
    return np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])


def rot_z(deg):
    a = math.radians(deg)
    return np.array([[math.cos(a), -math.sin(a), 0], [math.sin(a), math.cos(a), 0], [0, 0, 1]])


def tri_mask(raw, keep_vertex):
    return [np.all(keep_vertex[t], axis=1) for t in raw.subs]


def pick_component(raw, lab, near):
    """The component whose centroid is nearest `near` (game frame); fails loudly if the model changed."""
    best = None
    for c in np.unique(lab):
        d = float(np.linalg.norm(raw.v[lab == c].mean(0) - near))
        if best is None or d < best[0]:
            best = (d, c)
    if best[0] > 0.004:
        sys.exit(f"no component near {near} (nearest {best[0] * 100:.2f} cm): the game's model changed")
    return best[1]


# --- the Zibbo -------------------------------------------------------------------------------------------------------
def zibbo(raw):
    """Game frame: x across, y through, z up; modelled open (lid swung 148 deg over to +x). The case is ~1.55x a real
    one across and up but true through, so it is scaled to a real 38 x 13 mm case. The lid closes about the hinge line
    (y) found from its open pose; the wheel turns about its axle (y)."""
    lab = components(raw)
    case = pick_component(raw, lab, np.array([-0.0328, 0.0, -0.0191]))
    lid = pick_component(raw, lab, np.array([0.0293, 0.0, 0.0176]))
    wheel = pick_component(raw, lab, np.array([-0.0501, 0.0, 0.0248]))
    leaf = pick_component(raw, lab, np.array([-0.0036, 0.0, 0.0215]))     # the lid's hinge leaf: it turns with the lid
    lid_p = raw.v[lab == lid]
    case_p = raw.v[lab == case]
    wheel_p = raw.v[lab == wheel]

    # the lid's open angle and hinge: its long axis (PCA) is at `tilt` to x; closed, it lies along x on the case top
    m = lid_p.mean(0)
    _, _, vt = np.linalg.svd(lid_p - m)
    long_ax = vt[0] * np.sign(vt[0][0])
    tilt = math.degrees(math.atan2(long_ax[2], long_ax[0]))           # 32 deg: up toward +x
    open_deg = 180.0 - tilt                                          # rotation about +y from closed to open
    R = rot_y(open_deg)
    # closed lid: its oriented box on the case top, x over the case; the hinge solves c_open = P + R (c_closed - P)
    proj = (lid_p - m) @ vt.T
    c_obb = m + vt.T @ ((proj.max(0) + proj.min(0)) / 2)
    ext = proj.max(0) - proj.min(0)
    c_closed = np.array([(case_p[:, 0].min() + case_p[:, 0].max()) / 2, 0.0, case_p[:, 2].max() + ext[1] / 2])
    A = (np.eye(3) - R)[[0, 2]][:, [0, 2]]
    b = (c_obb - R @ c_closed)[[0, 2]]
    pxz = np.linalg.solve(A, b)
    hinge = np.array([pxz[0], 0.0, pxz[1]])
    # check: the lid closed with R^-1 about the hinge lands on the case top within a mm
    closed = (lid_p - hinge) @ R + hinge                  # R^-1 = R^T: (p - h) @ R == R^T (p - h)
    err_x = abs(closed[:, 0].min() - case_p[:, 0].min()), abs(closed[:, 0].max() - case_p[:, 0].max())
    err_z = closed[:, 2].min() - case_p[:, 2].max()
    if max(err_x) > 0.0015 or abs(err_z) > 0.0015:
        sys.exit(f"Zibbo lid doesn't close onto the case (x {err_x}, z gap {err_z}): refit the hinge")

    # game -> tool: x = x, y = -y, z = -z (top = -z); scaled to a real case: 38 mm across, 13 mm through
    sx = 0.038 / (case_p[:, 0].max() - case_p[:, 0].min())
    sy = 0.0128 / (case_p[:, 1].max() - case_p[:, 1].min())
    M = frame([[1, 0, 0], [0, -1, 0], [0, 0, -1]], [sx, sy, sx])
    cx = (case_p[:, 0].min() + case_p[:, 0].max()) / 2
    top = case_p[:, 2].max()
    offset = M @ np.array([cx, 0.0, top]) - np.array([0.0, 0.0, -0.008])       # the case top at z = -0.008, as before
    T = lambda p: to_tool(np.asarray(p, float)[None], M, offset)[0]

    wc = (wheel_p.min(0) + wheel_p.max(0)) / 2
    wr = (wheel_p[:, 0].max() - wheel_p[:, 0].min()) / 2
    keep_case = (lab != lid) & (lab != wheel) & (lab != leaf)
    parts = [Part("Case", raw, tri_mask(raw, keep_case), M, offset, (0, 0, 0)),
             Part("Wheel", raw, tri_mask(raw, lab == wheel), M, offset, T(wc)),
             Part("Lid", raw, tri_mask(raw, (lab == lid) | (lab == leaf)), M, offset, T(hinge), pre=(R.T, hinge))]
    # the wick: the chimney's centre at its top edge (the flame's root sits on the wick, a little below the rim)
    chim = pick_component(raw, lab, np.array([-0.0352, 0.0, 0.0275]))
    cp = raw.v[lab == chim]
    wick = np.array([(cp[:, 0].min() + cp[:, 0].max()) / 2 + 0.002, 0.0, cp[:, 2].max() - 0.004])
    # the lid's rotation in the tool frame: y is flipped, so the same physical swing is -open_deg about tool +y
    case_t = to_tool(case_p, M, offset)
    lid_t = parts[2].v + parts[2].pivot
    geo = {"ZibboHalfX": float(case_t[:, 0].max()), "ZibboHalfY": float(case_t[:, 1].max()),
           "ZibboCaseTop": float(case_t[:, 2].min()), "ZibboCaseBottom": float(case_t[:, 2].max()),
           "ZibboLidTop": float(lid_t[:, 2].min()), "ZibboHinge": T(hinge).tolist(), "ZibboLidOpen": -float(open_deg),
           "ZibboWheel": T(wc).tolist(), "ZibboWheelRadius": float(wr * sx), "ZibboWheelWidth": float((wheel_p[:, 1].max() - wheel_p[:, 1].min()) * sy),
           "ZibboWick": T(wick).tolist(), "ZibboChimneyTop": float(T(np.array([0, 0, cp[:, 2].max()]))[2]),
           "ZibboChimneyX": [float(T(np.array([cp[:, 0].min(), 0, 0]))[0]), float(T(np.array([cp[:, 0].max(), 0, 0]))[0])]}
    return parts, geo


# --- the SurvL -------------------------------------------------------------------------------------------------------
def surv(raw):
    """Game frame: y up the body (0 .. 8.9 cm with the head), a stormproof jet lighter: a windproof head with the jet on
    top, a flip cap on a side hinge (+x, modelled open: turned 180 deg about the hinge, hanging beside the head), the
    ignition lever under the head on the far side (-x), a wire bail (modelled splayed out; folded here against the body,
    or it would stick through the fingers)."""
    lab = components(raw)
    cap = pick_component(raw, lab, np.array([0.031, 0.066, 0.0]))
    bail = [c for c in np.unique(lab) if raw.v[lab == c][:, 0].max() < -0.0135]
    body_p = raw.v[(lab != cap) & ~np.isin(lab, bail)]
    cap_p = raw.v[lab == cap]
    head = pick_component(raw, lab, np.array([0.0008, 0.0833, 0.0]))
    head_p = raw.v[lab == head]
    # the cap hinge: the line (along z) half way between the open cap's rim and the body's top rim, on the +x side;
    # closed = the cap turned back 180 deg about it
    rim_y = cap_p[:, 1].max()
    hinge = np.array([(cap_p[:, 0].min() + body_p[:, 0].max()) / 2, rim_y, 0.0])
    R = rot_z(180.0)
    closed = (cap_p - hinge) @ R.T + hinge
    axis_x = (body_p[:, 0].max() + body_p[:, 0].min()) / 2
    off = (closed[:, 0].min() + closed[:, 0].max()) / 2 - axis_x
    if abs(off) > 0.002:
        sys.exit(f"SurvL cap doesn't close over the head ({off * 100:.2f} cm off axis): refit its hinge")
    # the bail folded flat against the body: turned about its top attachment so its far end comes back to the body
    bp = raw.v[np.isin(lab, bail)]
    pivot_b = np.array([bp[:, 0].max(), bp[:, 1].max(), 0.0])
    far = bp[np.argmin(bp[:, 0])]
    ang = math.degrees(math.atan2(far[0] - pivot_b[0], -(far[1] - pivot_b[1])))     # its splay from straight down
    # fold it as far toward the body as it goes while every wire stays 0.5 mm outside the body's surface (folding by its
    # whole splay buried the wires in the body)
    axis_xz = np.array([(body_p[:, 0].max() + body_p[:, 0].min()) / 2, (body_p[:, 2].max() + body_p[:, 2].min()) / 2])
    radius = (body_p[:, 2].max() - body_p[:, 2].min()) / 2
    fold = 0.0
    for a in np.arange(0.0, abs(ang) + 0.01, 0.5):
        q = (bp - pivot_b) @ rot_z(-math.copysign(a, ang)).T + pivot_b
        low = np.linalg.norm(bp - pivot_b, axis=1) > 0.015     # (the wire by its pins sits on the body by design)
        r = np.hypot(q[low, 0] - axis_xz[0], q[low, 2] - axis_xz[1])
        if r.min() < radius + 0.0003:
            break
        fold = a
    Rb = rot_z(-math.copysign(fold, ang))
    # game -> tool: x = x, y = z, z = -y (top = -z); the body's top rim at z = -0.010
    M = frame([[1, 0, 0], [0, 0, 1], [0, -1, 0]], [1.0, 1.0, 1.0])
    ring = pick_component(raw, lab, np.array([0.0, 0.0764, 0.0]))
    ring_top = raw.v[lab == ring][:, 1].max()
    axis_z = (body_p[:, 2].max() + body_p[:, 2].min()) / 2
    offset = M @ np.array([axis_x, ring_top, axis_z]) - np.array([0.0, 0.0, -0.010])
    T = lambda p: to_tool(np.asarray(p, float)[None], M, offset)[0]
    keep_body = (lab != cap) & ~np.isin(lab, bail)
    # the ignition lever: the ribbed tab under the head on -x, standing ~1.2-2 mm proud of the round body (its face: every vertex there more
    # than 15 mm off the axis, 55-78 mm up). Cut from the body as its own part so the thumb can press it in (Joel 2026-12-05: "the thumb does
    # not appear to operate the lighter"); its side walls stay with the body, so pressed in it sinks between them.
    rr = np.hypot(raw.v[:, 0] - axis_x, raw.v[:, 2] - axis_z)
    lever_v = keep_body & (raw.v[:, 0] < axis_x) & (rr > 0.0150) & (raw.v[:, 1] > 0.050) & (raw.v[:, 1] < 0.082)
    lever_tris = tri_mask(raw, lever_v)
    if int(lever_v.sum()) < 20 or sum(int(m.sum()) for m in lever_tris) < 10:
        sys.exit(f"SurvL lever not found where expected ({int(lever_v.sum())} vertices): refit its region")
    body_tris = [m & ~l for m, l in zip(tri_mask(raw, keep_body), lever_tris)]
    lever_c = raw.v[lever_v].mean(0)
    parts = [Part("Body", raw, body_tris, M, offset, (0, 0, 0)),
             Part("Cap", raw, tri_mask(raw, lab == cap), M, offset, T(hinge), pre=(R.T, hinge)),
             Part("Bail", raw, tri_mask(raw, np.isin(lab, bail)), M, offset, T(pivot_b), pre=(Rb, pivot_b)),
             Part("Lever", raw, lever_tris, M, offset, T(lever_c))]
    # the jet: the round port on the head's raised step (its highest flat), the lever: the ribbed black tab on -x
    top_y = head_p[:, 1].max()
    port = head_p[head_p[:, 1] > top_y - 0.0004]
    jet = np.array([port[:, 0].mean(), top_y, port[:, 2].mean()])
    lever = np.array([body_p[:, 0].min(), 0.069, axis_z])
    body_t = to_tool(body_p, M, offset)
    cap_t = parts[1].v + parts[1].pivot
    geo = {"SurvRadius": float((body_p[:, 2].max() - body_p[:, 2].min()) / 2), "SurvBodyTop": -0.010,
           "SurvBodyBottom": float(body_t[:, 2].max()), "SurvHeadTop": float(T(np.array([0, top_y, 0]))[2]),
           "SurvJet": T(jet).tolist(), "SurvLever": T(lever).tolist(), "SurvCapHinge": T(hinge).tolist(), "SurvCapOpen": 180.0,
           "SurvCapTop": float(cap_t[:, 2].min()), "SurvCapRadius": float((cap_p[:, 2].max() - cap_p[:, 2].min()) / 2),
           # the lever pressed in: along +x (into the body), as far as its face stands proud of the body (less a hair, so it stays visible)
           "SurvLeverTravel": float(max(0.0008, rr[lever_v].mean() - 0.0146))}
    return parts, geo


# --- output ----------------------------------------------------------------------------------------------------------
POINTS = ("ZibboWick", "ZibboWheel", "ZibboHinge", "SurvJet", "SurvLever", "SurvCapHinge")
SCALARS = ("ZibboLidOpen", "ZibboWheelRadius", "SurvCapOpen", "SurvLeverTravel")


def write_bin(path, tools, geo):
    """NTP3: point count; per point: name, 3f; scalar count; per scalar: name, f; tool count; per tool: name, part count;
    per part: name, pivot (3f), vertex count, submesh count, positions (3f), normals (3f), tangents (4f), uvs (2f), per
    submesh: material slot (u8), index count, indices (u16). Little-endian; names are a length byte and UTF-8."""
    def s(x):
        b = x.encode()
        return struct.pack("<B", len(b)) + b
    out = [b"NTP3", struct.pack("<I", len(POINTS))]
    for k in POINTS:
        out += [s(k), struct.pack("<3f", *geo[k])]
    out += [struct.pack("<I", len(SCALARS))]
    for k in SCALARS:
        out += [s(k), struct.pack("<f", float(geo[k]))]
    out += [struct.pack("<I", len(tools))]
    for name, parts in tools:
        out += [s(name), struct.pack("<I", len(parts))]
        for p in parts:
            out += [s(p.name), struct.pack("<3f", *p.pivot), struct.pack("<II", len(p.v), len(p.subs))]
            out += [np.asarray(p.v, "<f4").tobytes(), np.asarray(p.n, "<f4").tobytes(), np.asarray(p.tg, "<f4").tobytes(),
                    np.asarray(p.uv, "<f4").tobytes()]
            for mat, sub in zip(p.mats, p.subs):
                if len(p.v) > 65535:
                    sys.exit("part too large for 16-bit indices")
                out += [struct.pack("<BI", mat, sub.size), np.asarray(sub, "<u2").tobytes()]
    data = b"".join(out)
    os.makedirs(os.path.dirname(os.path.abspath(path)), exist_ok=True)
    with open(path, "wb") as fh:
        fh.write(data)
    return len(data)


# --- cigarette packs ---------------------------------------------------------------------------------------------
PACKS = "cigarettes"            # (under ITEMS) every pack bundle in it: the four vanilla packs, which variants share


class PackBox:
    """A pack's box as the game models it (its frame, its UVs), for the client to cut into a body and a hinged lid
    (PackModel.cs): the vanilla packs are one sealed 24-vertex box each, no lid, no inside. Written to the part file as tool
    "pack/<bundle name>", part "Box"."""

    def __init__(self, raw):
        self.name = "Box"
        self.pivot = np.zeros(3)
        self.v, self.n, self.tg, self.uv = raw.v, raw.n, raw.tg, raw.uv
        self.mats = [0]
        self.subs = [np.concatenate(raw.subs)]

    def obj(self, path):
        Part.obj(self, path)


def pack_boxes(spt):
    """{bundle name: PackBox} for every pack bundle whose visible model is the 24-vertex box (anything else is left out:
    the client then keeps that pack out of the hands, and says so)."""
    out = {}
    folder = os.path.join(spt, ITEMS, PACKS)
    for f in sorted(os.listdir(folder)):
        if not f.endswith(".bundle"):
            continue
        env = UnityPy.load(os.path.join(folder, f))
        meshes = [o for o in env.objects if o.type.name == "Mesh" and o.read().m_Name == "model"]
        if len(meshes) != 1:
            print(f"pack {f}: {len(meshes)} meshes named model, left out")
            continue
        o = meshes[0]
        h = MeshHandler(o.read())
        h.process()
        v = np.array(h.m_Vertices, float).reshape(-1, 3)
        if len(v) != 24:
            print(f"pack {f}: {len(v)} vertices (not the plain box), left out")
            continue
        idx = np.array(h.m_IndexBuffer, int)
        subs = []
        for sm in o.read_typetree()["m_SubMeshes"]:
            first = sm["firstByte"] // (2 if h.m_Use16BitIndices else 4)
            subs.append(idx[first:first + sm["indexCount"]].reshape(-1, 3))
        raw = Raw(v, np.array(h.m_Normals, float).reshape(24, -1)[:, :3], np.array(h.m_Tangents, float).reshape(24, -1)[:, :4],
                  np.array(h.m_UV0, float).reshape(24, -1)[:, :2], subs)
        out[f[:-len(".bundle")]] = PackBox(raw)
    return out


def build(spt):
    raws = {k: read_mesh(spt, k) for k in SOURCES}
    zp, zg = zibbo(raws["zibbo"])
    sp, sg = surv(raws["surv"])
    return {"zibbo": zp, "surv": sp}, {**zg, **sg}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    ap.add_argument("--art", required=True, help="tools/art output (tools.json is merged)")
    ap.add_argument("--bin", help="the client's runtime part file")
    a = ap.parse_args()
    tools, geo = build(a.spt)
    os.makedirs(a.art, exist_ok=True)
    path = os.path.join(a.art, "tools.json")
    merged = json.load(open(path)) if os.path.exists(path) else {}
    merged.update(geo)
    for name, box in pack_boxes(a.spt).items():
        tools[f"pack/{name}"] = [box]
    for tool, parts in tools.items():
        for p in parts:
            p.obj(os.path.join(a.art, f"game_{tool.replace('/', '_')}_{p.name.lower()}.obj"))
        if tool not in SOURCES:
            continue
        for name, img in read_textures(a.spt, tool).items():
            img.save(os.path.join(a.art, f"game_{tool}_{name}.png"))
    merged["_game"] = 1
    with open(path, "w") as fh:
        json.dump(merged, fh, indent=2)
    print("geometry", json.dumps({k: (np.round(v, 4).tolist() if isinstance(v, list) else round(v, 4)) for k, v in geo.items()}))
    for tool, parts in tools.items():
        print(tool, [(p.name, len(p.v), [len(s) for s in p.subs], np.round(p.pivot, 4).tolist()) for p in parts])
    if a.bin:
        n = write_bin(a.bin, [(k, v) for k, v in tools.items()], merged)
        print(f"wrote {a.bin} ({n} bytes)")


if __name__ == "__main__":
    main()
