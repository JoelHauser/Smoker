"""The ignition tools' moving parts, cut from the game's own models.

    python -I tools/art/gameart.py --spt C:/HUH --art ART [--bin src/Smoker.Client/Generated/toolparts.bin]

The game's Zibbo, SurvL, matchbox and hunting-matches models are single static meshes, and not CPU-readable in game
(m_IsReadable false), so the client can't cut them at runtime. This reads them from the local install, splits each into
the parts that move (by connected component: the Zibbo's lid and wheel, the SurvL's cap and bail; the matchbox tray by
its faces), puts each part in the lighter carrier's frame (x across, y through, top = -z) with its pivot at the part's
origin and its rest pose closed (lid shut, cap on, tray in, bail folded), and keeps the original UVs, normals and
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
    "match": ("matches/item_matches.bundle", "matches_LOD0"),
    "hunt": ("item_barter_flammable_huntermatches/item_barter_flammable_huntermatches.bundle", "item_barter_flammable_huntermatches_LOD0"),
}
TEXTURES = {"zibbo": ["lighters_d", "lighters_d_gold"], "surv": ["item_barter_flammable_survlighter_D"], "match": ["matches_d"],
            "hunt": ["item_barter_flammable_huntermatches_D", "item_barter_flammable_huntermatches_plastic_D"]}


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


# --- the matchbox ----------------------------------------------------------------------------------------------------
def matchbox(raw):
    """Game frame: x along the box (5 cm sleeve), y through, z across; one welded mesh, its tray modelled 1 cm out at
    +x. The tray (its end, walls, floor, the strip of matches showing, the back wall seen through the far end) is cut
    from the sleeve by its faces; it exists only as that stub, so it travels from closed (flush) to 4 mm past the model's
    pose (1.4 cm out): any further and the empty inside of the sleeve would show."""
    t = raw.subs[0]
    v = raw.v
    lo_x = v[:, 0].min()
    p = v[t]
    xmin, xmax = p[:, :, 0].min(1), p[:, :, 0].max(1)
    fn = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    fn /= np.linalg.norm(fn, axis=1, keepdims=True) + 1e-12
    sleeve_end = 0.0208
    tray = xmin >= 0.0170
    rim = (np.abs(xmin - sleeve_end) < 2e-4) & (np.abs(xmax - sleeve_end) < 2e-4) & (fn[:, 0] > 0.9)
    lip = (xmax <= sleeve_end + 2e-4) & (fn[:, 1] < -0.9) & (p[:, :, 1].min(1) > 0.006)
    back = (np.abs(xmin - (-0.0212)) < 2e-4) & (np.abs(xmax - (-0.0212)) < 2e-4)
    is_tray = (tray & ~rim & ~lip) | back
    # sleeve centre at the origin; game -> tool is the identity (the clips' box frame: x along, y through, z across)
    sleeve = v[t[~is_tray].ravel()]
    c = (sleeve.min(0) + sleeve.max(0)) / 2
    M = frame(np.eye(3), [1.0, 1.0, 1.0])
    # closed: the tray's back wall flush with the sleeve's -x end
    closed_shift = (lo_x + 0.0003) - (-0.0212 - 0.0)  # move the tray this far in x to close it
    parts = [Part("Sleeve", raw, [~is_tray], M, c, (0, 0, 0)),
             Part("Tray", raw, [is_tray], M, c, (0, 0, 0), pre=(np.eye(3), np.zeros(3)))]
    parts[1].v = parts[1].v + np.array([closed_shift, 0.0, 0.0])
    half = (sleeve.max(0) - sleeve.min(0)) / 2
    geo = {"BoxHalfX": float(half[0]), "BoxHalfY": float(half[1]), "BoxHalfZ": float(half[2]),
           "TrayModelled": float(-closed_shift), "TrayOpen": float(-closed_shift + 0.004),
           # the match strip in the tray: matches lie across the box (along z), heads at -z... measured in previews
           "StrikerZ": float(half[2])}
    return parts, geo


# --- the hunting matches ---------------------------------------------------------------------------------------------
def huntcard(raw):
    """Game frame: a blister card in the xz plane (y up off the card), seven storm matches along x under a clear
    blister (submesh 0, transparent). The match in the front row (lowest z that is a match) comes out: it is cut from the
    card (so the card shows an empty blister once it is taken) and is the match the right hand holds. It is the match
    at +z, nearest the card's free end: the left fist holds the card by its -z end."""
    lab = components(raw)
    # matches: components ~6 cm along x, 4-5 mm across z, under the blister; the blister's bubbles are the 46-vertex ones
    cands = []
    for c in np.unique(lab):
        q = raw.v[lab == c]
        ext = q.max(0) - q.min(0)
        in_card = any(np.any(np.all(lab[t] == c, axis=1)) for t in raw.subs[1:])
        if ext[0] > 0.05 and ext[2] < 0.007 and in_card:
            cands.append((q[:, 2].mean(), c))
    cands.sort()
    # which row pops (HUNT_ROW, 0 = -z ... last = +z, the default): with the card face down on the left palm the +z row
    # lies under the left fingertips, and the right hand picking it met them (~20 mm) at every pick key
    row = os.environ.get("HUNT_ROW", "last")
    take = cands[-1 if row == "last" else int(row)][1]
    M = frame(np.eye(3), [1.0, 1.0, 1.0])
    card = raw.v
    c = np.array([(card[:, 0].min() + card[:, 0].max()) / 2, 0.0, (card[:, 2].min() + card[:, 2].max()) / 2])
    mp = raw.v[lab == take]
    # the back seal over the taken match: the game's backing is one plain slab, so the match came out THROUGH it (Joel,
    # 2026-11-26: "the match appears through the packaging"). The slab is rebuilt with that match's slot torn open on
    # three sides: a paper flap hinged on the card-edge side (Flap), pushed open by the match as it comes out
    raw, flap_mask, hole = tear_seal(raw, lab, mp)
    lab = np.concatenate([lab, np.full(len(raw.v) - len(lab), -1)])
    not_flap = [~f for f in flap_mask]
    # the held match in its own frame: tail at the origin, along +z (as the right hand's grip expects), head at +z
    parts = [Part("Card", raw, [~np.all(lab[t] == take, axis=1) & nf for t, nf in zip(raw.subs, not_flap)], M, c, (0, 0, 0)),
             Part("Slot", raw, [np.all(lab[t] == take, axis=1) for t in raw.subs], M, c, (0, 0, 0)),
             Part("Flap", raw, flap_mask, M, c, to_tool(hole["hinge"][None], M, c)[0])]
    # which end is the head: the coated end is thicker (more extent in y and z)
    xs = mp[:, 0]
    lo, hi = xs.min(), xs.max()
    thick = lambda sel: float((mp[sel][:, 1].max() - mp[sel][:, 1].min()) + (mp[sel][:, 2].max() - mp[sel][:, 2].min()))
    head_hi = thick(xs > hi - 0.01) > thick(xs < lo + 0.01)
    # match frame: z along the stick (tail -> head), x across the card, y off the card
    if head_hi:
        Rm = np.array([[0, 0, -1], [0, 1, 0], [1, 0, 0]], float)          # rows: tool axes in game coords (x=-z, y=y, z=x)
        end = mp[xs < lo + 0.005]
        tail = np.array([lo, (end[:, 1].max() + end[:, 1].min()) / 2, (end[:, 2].max() + end[:, 2].min()) / 2])
    else:
        Rm = np.array([[0, 0, 1], [0, 1, 0], [-1, 0, 0]], float)
        end = mp[xs > hi - 0.005]
        tail = np.array([hi, (end[:, 1].max() + end[:, 1].min()) / 2, (end[:, 2].max() + end[:, 2].min()) / 2])
    Mm = frame(Rm, [1.0, 1.0, 1.0])
    held = Part("HeldMatch", raw, [np.all(lab[t] == take, axis=1) for t in raw.subs], Mm, Mm @ tail, (0, 0, 0))
    length = float(hi - lo)
    # the coated head: where the stick's thickness steps up (radius about the match's axis, along it)
    # (per 2 mm slice: the stick is ~2.5 mm through, the coat ~5)
    z = held.v[:, 2]
    stick_t = np.ptp(held.v[z < length * 0.3, 1])
    coat_from = length
    for z0 in np.arange(length - 0.002, 0.0, -0.002):
        sl = (z >= z0) & (z < z0 + 0.002)
        if sl.sum() >= 3 and np.ptp(held.v[sl, 1]) > stick_t * 1.5:
            coat_from = float(z0)
        elif coat_from < length:
            break
    # two submeshes, stick and coat, both the card's material (slot 1): the coat chars on its own (ToolLook.Char)
    tris = np.vstack([t for t in held.subs if len(t)])
    zc = held.v[tris, 2].mean(1)
    held.subs = [tris[zc < coat_from], tris[zc >= coat_from]]
    held.mats = [1, 1]
    cards = to_tool(card, M, c)
    geo = {"CardHalfX": float((cards[:, 0].max() - cards[:, 0].min()) / 2), "CardHalfY": float(cards[:, 1].max() / 2),
           "CardHalfZ": float((cards[:, 2].max() - cards[:, 2].min()) / 2), "CardMinY": float(cards[:, 1].min()),
           "HuntLength": length, "HuntCoatLength": length - coat_from, "HuntSlot": [float(x) for x in to_tool(mp.mean(0)[None], M, c)[0]],
           "HuntSlotHeadX": 1.0 if head_hi else -1.0,
           # the slot match's real ends (tool frame): its tail point is the held match's origin (the vertex mean sits
           # 4 mm toward the thicker head, and the swap at the pick jumped by that)
           "HuntSlotTail": [float(x) for x in to_tool(tail[None], M, c)[0]],
           "HuntSlotX": [float(lo - c[0]), float(hi - c[0])],
           # the torn seal (tool frame): the hinge line (along x, on the back face), the hole's x span and its z span
           # (torn edge's mean .. hinge), the match's cross-section in the card (z span, y span: the flap is fitted to it)
           "HuntFlapHinge": [float(x) for x in to_tool(hole["hinge"][None], M, c)[0]],
           "HuntHoleX": [float(hole["x"][0] - c[0]), float(hole["x"][1] - c[0])],
           "HuntHoleZ": [float(hole["z"][0] - c[2]), float(hole["z"][1] - c[2])],
           "HuntSlotZ": [float(mp[:, 2].min() - c[2]), float(mp[:, 2].max() - c[2])],
           "HuntSlotY": [float(mp[:, 1].min()), float(mp[:, 1].max())],
           "HuntBackY": float(hole["y"][0]), "HuntFrontY": float(hole["y"][1]),
           # which side the flap hinges on: +1 the card-edge side (+z), -1 the inner side (it opens toward -z)
           "HuntFlapSide": float(hole["side"])}
    return parts + [held], geo


def _clip(poly, axis, value, keep_le):
    """Sutherland-Hodgman: a convex polygon (list of (x, z)) cut by the line coord[axis] = value."""
    out = []
    n = len(poly)
    for i in range(n):
        a, b = poly[i], poly[(i + 1) % n]
        ina = (a[axis] <= value + 1e-12) if keep_le else (a[axis] >= value - 1e-12)
        inb = (b[axis] <= value + 1e-12) if keep_le else (b[axis] >= value - 1e-12)
        if ina:
            out.append(a)
        if ina != inb:
            f = (value - a[axis]) / (b[axis] - a[axis])
            out.append((a[0] + f * (b[0] - a[0]), a[1] + f * (b[1] - a[1])))
    return out


def _convex_order(pts):
    c = np.mean(pts, axis=0)
    return sorted(pts, key=lambda p: math.atan2(p[1] - c[1], p[0] - c[0]))


def tear_seal(raw, lab, mp, margin=0.0006, tooth=0.00035, seed=7, side=None):
    """The card's backing slab rebuilt with the slot of match `mp` torn open on three sides, the fourth (the card-edge
    side, +z) a hinge. Returns (raw with the new triangles in submesh 1 and the old slab's removed, per-submesh flap
    triangle masks, hole: hinge point, x and z spans, y of back and front faces; game frame).

    The slab's two big faces map UVs linearly in x and z (fitted here from its own vertices, so the print lines up);
    the torn edge is a slightly ragged polyline shared by the card and the flap, so the closed flap fills the hole
    exactly. Every piece is a convex polygon triangulated about its centroid, with the neighbours' vertices on its edges
    inserted (no T-junctions to crack).

    side: +1 hinges the flap on the card-edge side (+z), -1 on the inner side (HUNT_HINGE outer/inner; the default
    inner: hinged on the edge side, the open flap stood where the right hand's middle finger hangs while it picks,
    11 mm in it, 1.4-1.9 s). The cut is made in a frame mirrored in z for -1, so one construction serves both."""
    S = side if side is not None else (1.0 if os.environ.get("HUNT_HINGE", "inner") == "outer" else -1.0)
    # the slab: thin in y, the size of the card
    slab = None
    for cmp in np.unique(lab):
        q = raw.v[lab == cmp]
        ext = q.max(0) - q.min(0)
        if ext[1] < 0.001 and ext[0] > 0.06 and ext[2] > 0.06:
            slab = cmp
    if slab is None:
        sys.exit("hunting card: no backing slab found (the game's model changed)")
    si = np.where(lab == slab)[0]
    sv, sn = raw.v[si], raw.n[si]
    y0, y1 = float(sv[:, 1].min()), float(sv[:, 1].max())
    back, front = si[sn[:, 1] < -0.9], si[sn[:, 1] > 0.9]

    def uv_map(ids):
        A = np.c_[raw.v[ids][:, 0], raw.v[ids][:, 2], np.ones(len(ids))]
        sol, *_ = np.linalg.lstsq(A, raw.uv[ids], rcond=None)
        err = float(np.abs(A @ sol - raw.uv[ids]).max())
        if err > 0.002:
            sys.exit(f"hunting card: the backing's UVs aren't planar ({err:.4f}): cut the seal another way")
        return lambda x, z: np.array([x, z, 1.0]) @ sol
    uv_back, uv_front = uv_map(back), uv_map(front)
    tg_back, tg_front = raw.tg[back[0]].copy(), raw.tg[front[0]].copy()

    # the outline (convex, chamfered corners) from the back face's vertices
    # (all z below are in the mirrored frame: z_real = S * z)
    outline = _convex_order([(float(p[0]), S * float(p[2])) for p in raw.v[back]])
    # the hole: the match's footprint and a margin; hinge at the +z side of the (mirrored) frame
    hx0, hx1 = float(mp[:, 0].min()) - margin, float(mp[:, 0].max()) + margin
    mz = S * mp[:, 2]
    hz0, hz1 = float(mz.min()) - margin, float(mz.max()) + margin
    xl = min(p[0] for p in outline)
    xr = max(p[0] for p in outline)
    # the outline's straight sides must cover the hole's z span (the chamfers are at the corners)
    side_z = [p[1] for p in outline if abs(p[0] - xl) < 1e-5]
    if not (min(side_z) <= hz0 - 2 * tooth and max(side_z) >= hz1):
        sys.exit("hunting card: the torn slot reaches the card's chamfered corner")
    # the torn edge: points along x, z jittered round hz0 (deterministic)
    rng = np.random.default_rng(seed)
    nseg = 16
    ex = np.linspace(hx0, hx1, nseg + 1)
    ez = hz0 + rng.uniform(-tooth, tooth, nseg + 1)
    ez[0] = ez[-1] = hz0
    zb = hz0 - 2 * tooth                       # the card's own pieces stop here; a band of quads meets the ragged edge

    card_polys = [_clip(outline, 1, zb, True), _clip(outline, 1, hz1, False),
                  [(xl, zb), (hx0, zb), (hx0, hz1), (xl, hz1)], [(hx1, zb), (xr, zb), (xr, hz1), (hx1, hz1)]]
    card_polys += [[(ex[i], zb), (ex[i + 1], zb), (ex[i + 1], ez[i + 1]), (ex[i], ez[i])] for i in range(nseg)]
    flap_polys = [[(ex[i], ez[i]), (ex[i + 1], ez[i + 1]), (ex[i + 1], hz1), (ex[i], hz1)] for i in range(nseg)]

    def triangulate(polys):
        allpts = {(round(p[0], 7), round(p[1], 7)) for poly in polys for p in poly}
        tris = []
        for poly in polys:
            ring = []
            for i in range(len(poly)):
                a, b = np.array(poly[i]), np.array(poly[(i + 1) % len(poly)])
                ring.append(tuple(a))
                ab = b - a
                L = float(np.dot(ab, ab))
                on = []
                for q in allpts:
                    qa = np.array(q) - a
                    f = float(np.dot(qa, ab)) / L if L > 0 else 0.0
                    if 1e-6 < f < 1 - 1e-6 and abs(ab[0] * qa[1] - ab[1] * qa[0]) / math.sqrt(L) < 2e-7:
                        on.append((f, q))
                ring += [q for _, q in sorted(on)]
            if len(ring) == 3:
                tris.append(ring)
            elif len(ring) == 4:
                tris += [[ring[0], ring[1], ring[2]], [ring[0], ring[2], ring[3]]]
            else:
                cen = tuple(np.mean(ring, axis=0))
                tris += [[cen, ring[i], ring[(i + 1) % len(ring)]] for i in range(len(ring))]
        return [t for t in tris if abs((t[1][0] - t[0][0]) * (t[2][1] - t[0][1]) - (t[1][1] - t[0][1]) * (t[2][0] - t[0][0])) > 1e-12]

    V, N, TG, UV, card_t, flap_t = [], [], [], [], [], []

    def add_tri(ps, n, tg, uvf, dest):
        """Three 3D points, wound so (b-a)x(c-a) points along n (the source mesh's convention)."""
        a, b, cc = (np.asarray(p, float) * np.array([1.0, 1.0, S]) for p in ps)       # back to the real frame
        n = np.asarray(n, float) * np.array([1.0, 1.0, S])
        if np.dot(np.cross(b - a, cc - a), n) < 0:
            b, cc = cc, b
        base = len(raw.v) + len(V)
        for p in (a, b, cc):
            V.append(p)
            N.append(n)
            TG.append(tg)
            UV.append(uvf(p[0], p[2]))
        dest.append((base, base + 1, base + 2))

    def faces(polys, dest):
        for t in triangulate(polys):
            add_tri([(x, y0, z) for x, z in t], np.array([0.0, -1.0, 0.0]), tg_back, uv_back, dest)
            add_tri([(x, y1, z) for x, z in t], np.array([0.0, 1.0, 0.0]), tg_front, uv_front, dest)

    def wall(p, q, n, dest):
        """A 0.4 mm strip between (x, z) points p and q, through the slab, facing n (x, z)."""
        n3 = np.array([n[0], 0.0, n[1]], float)
        n3 /= np.linalg.norm(n3)
        a, b, cc, d = (p[0], y0, p[1]), (q[0], y0, q[1]), (q[0], y1, q[1]), (p[0], y1, p[1])
        add_tri([a, b, cc], n3, tg_back, uv_back, dest)
        add_tri([a, cc, d], n3, tg_back, uv_back, dest)

    faces(card_polys, card_t)
    faces(flap_polys, flap_t)
    for i in range(nseg):
        p, q = (ex[i], ez[i]), (ex[i + 1], ez[i + 1])
        dz = (q[0] - p[0], q[1] - p[1])
        wall(p, q, (-dz[1], dz[0]), card_t)          # the card's torn edge faces the hole (+z)
        wall(p, q, (dz[1], -dz[0]), flap_t)          # the flap's faces the card (-z)
    wall((hx0, hz0), (hx0, hz1), (1.0, 0.0), card_t)
    wall((hx1, hz0), (hx1, hz1), (-1.0, 0.0), card_t)
    wall((hx0, hz1), (hx1, hz1), (0.0, -1.0), card_t)          # the crease, seen once the flap is up
    wall((hx0, hz0), (hx0, hz1), (-1.0, 0.0), flap_t)
    wall((hx1, hz0), (hx1, hz1), (1.0, 0.0), flap_t)

    old = [np.all(lab[t] == slab, axis=1) for t in raw.subs]
    subs = [t[~o] for t, o in zip(raw.subs, old)]
    n_old = [len(s) for s in subs]
    subs[1] = np.vstack([subs[1], np.array(card_t, int), np.array(flap_t, int)])
    out = Raw(np.vstack([raw.v, V]), np.vstack([raw.n, N]), np.vstack([raw.tg, TG]), np.vstack([raw.uv, UV]), subs)
    flap_mask = [np.zeros(len(s), bool) for s in subs]
    flap_mask[1][n_old[1] + len(card_t):] = True
    hole = {"hinge": np.array([(hx0 + hx1) / 2, y0, S * hz1]), "x": (hx0, hx1), "z": tuple(sorted((S * hz0, S * hz1))),
            "y": (y0, y1), "side": S}
    return out, flap_mask, hole


# --- the classic match: a custom stick, textured from the game's matchbox texture -------------------------------------
def classic_match(raw_box, geo_box):
    """A single match (the game has none outside the box): a square stick with a rounded head, its UVs on one match of
    the matchbox texture's strip of matches (the tray's top face), so it is the game's own wood and head paint."""
    t = raw_box.subs[0]
    p = raw_box.v[t]
    fn = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    fn /= np.linalg.norm(fn, axis=1, keepdims=True) + 1e-12
    strip = (np.abs(p[:, :, 1] - 0.0042) < 3e-4).all(1) & (fn[:, 1] > 0.9)
    uvs = raw_box.uv[t[strip].ravel()]
    # in the texture the strip's matches stand upright, side by side along u, heads down (low v); one clean match is
    # at u 0.25 (8 px wide), its visible stick from v 0.4355 (the strip's edge) to the head at v 0.27
    if not (uvs[:, 0].min() < 0.25 < uvs[:, 0].max() and uvs[:, 1].min() < 0.27 and uvs[:, 1].max() > 0.43):
        sys.exit(f"the matchbox texture's strip moved ({uvs.min(0)} .. {uvs.max(0)}): pick the match's UVs again")
    return {"MatchUvTail": [0.25, 0.4355], "MatchUvHead": [0.25, 0.27], "MatchUvWidth": 0.016}


class Built:
    """A part made here (not cut from a game mesh)."""

    def __init__(self, name, v, n, tg, uv, subs, mats):
        self.name, self.v, self.n, self.tg, self.uv, self.subs, self.mats = name, v, n, tg, uv, subs, mats
        self.pivot = np.zeros(3)

    obj = Part.obj


def classic_match_part(G):
    """The held classic match: a square stick and a rounded head (ToolArt's sizes), UVs on one match of the game's
    matchbox texture, drawn with the matchbox's own material (slot 0); submesh 0 the stick, 1 the head (it chars)."""
    L, hw, hl, hr = G["MatchLength"], G["MatchHalfWidth"], G["MatchHeadLength"], G["MatchHeadRadius"]
    (u0, v0), (u1, v1), w = G["MatchUvTail"], G["MatchUvHead"], G["MatchUvWidth"]
    V, N, UV, stick, head = [], [], [], [], []

    def uv_at(z, side):
        f = min(max(z / (L - hl * 0.5), 0.0), 1.0)
        return (u0 + (u1 - u0) * f + side * w * 0.35, v0 + (v1 - v0) * f)

    z1 = L - hl * 0.6
    corners = [(hw, hw), (-hw, hw), (-hw, -hw), (hw, -hw)]
    for k in range(4):
        (ax, ay), (bx, by) = corners[k], corners[(k + 1) % 4]
        nx, ny = (ax + bx) / 2, (ay + by) / 2
        nn = math.hypot(nx, ny)
        b = len(V)
        for (x, y), z, side in (((ax, ay), 0.0, -1), ((bx, by), 0.0, 1), ((bx, by), z1, 1), ((ax, ay), z1, -1)):
            V.append((x, y, z))
            N.append((nx / nn, ny / nn, 0.0))
            UV.append(uv_at(z, side))
        stick += [(b, b + 2, b + 1), (b, b + 3, b + 2)]
    b = len(V)
    for x, y in corners:
        V.append((x, y, 0.0))
        N.append((0.0, 0.0, -1.0))
        UV.append(uv_at(0.0, 0))
    stick += [(b, b + 1, b + 2), (b, b + 2, b + 3)]
    rings, seg = 6, 10
    zc = L - hl / 2
    b = len(V)
    for i in range(rings + 1):
        a = -math.pi / 2 + math.pi * i / rings
        for j in range(seg):
            c = 2 * math.pi * j / seg
            x, y, z = hr * math.cos(a) * math.cos(c), hr * math.cos(a) * math.sin(c), hl / 2 * math.sin(a)
            V.append((x, y, zc + z))
            nv = np.array([x / hr ** 2, y / hr ** 2, z / (hl / 2) ** 2])
            N.append(tuple(nv / (np.linalg.norm(nv) + 1e-12)))
            UV.append(uv_at(zc + z, math.cos(c)))
    for i in range(rings):
        for j in range(seg):
            a0, a1 = b + i * seg + j, b + i * seg + (j + 1) % seg
            head += [(a0, a1, a0 + seg), (a1, a1 + seg, a0 + seg)]
    V, N = np.array(V), np.array(N)
    # tangents: across the stick (u runs across a match in the texture)
    tg = np.cross(N, [0.0, 0.0, 1.0])
    tg[np.linalg.norm(tg, axis=1) < 1e-6] = [1.0, 0.0, 0.0]
    tg /= np.linalg.norm(tg, axis=1, keepdims=True)
    return Built("HeldMatch", V, N, np.c_[tg, np.ones(len(V))], np.array(UV), [np.array(stick), np.array(head)], [0, 0])


# --- output ----------------------------------------------------------------------------------------------------------
POINTS = ("ZibboWick", "ZibboWheel", "ZibboHinge", "SurvJet", "SurvLever", "SurvCapHinge")
SCALARS = ("ZibboLidOpen", "ZibboWheelRadius", "SurvCapOpen", "SurvLeverTravel", "TrayOpen", "MatchLength", "MatchHeadLength", "HuntLength",
           "HuntCoatLength")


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
    mp, mg = matchbox(raws["match"])
    hp, hg = huntcard(raws["hunt"])
    mg.update(classic_match(raws["match"], mg))
    return {"zibbo": zp, "surv": sp, "match": mp, "hunt": hp}, {**zg, **sg, **mg, **hg}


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
    tools["match"] = tools["match"] + [classic_match_part(merged)]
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
