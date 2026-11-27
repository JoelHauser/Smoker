"""Offline first-person preview of the Smoker clips: the game's real hands mesh skinned with the clip pose,
the cigarette and lighter on their carriers, seen from the in-game camera.

    python -I tools/clips/preview.py --spt H:/SPT4.1.X --bundle unity/Build/smoker.bundle \
        --clip smoker_start --times 0.5,1.0,1.5 --out preview.png [--hands hands_bear_tactical_long]

Camera model (fitted, not assumed): from the 2026-11-23 raid log (FOV 65, 3440x1440, squash 0.79) the
viewport positions of cigarette, lighter and both palms at known clip times fit a rigid camera within
1 cm: the camera sits on Camera_animated and looks along its -Y with +Z up (CAMERA_OFFSET, +-4 deg of
sway between samples). Hands, props and camera live in the hands-prefab root frame squashed (1,1,0.79).

This is a PREVIEW: flat-shaded, no IK/procedural sway, TwistRelax approximated. It is for judging poses
and contacts before a raid, not a substitute for seeing it in game.
"""
import argparse
import math
import os
import sys

import numpy as np
import UnityPy
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import cliplib  # noqa: E402
import rigfk  # noqa: E402

STREAMING = "EscapeFromTarkov_Data/StreamingAssets/Windows/assets/content"
CRICKENT = "items/barter/lighters/item_crickent.bundle"
LIGHTER_SCALE = 0.75  # the game's Crickent loot model is 11.3 cm; held at 0.75 it is a real 8.5 cm lighter (CigaretteVisuals.AddCrickent)
SQUASH = np.array([1.0, 1.0, 0.79])
FLAME_BASE = None  # the flame's root on the scaled nozzle, lighter frame (set by load_props)
FOV = 65.0
ASPECT = 3440 / 1440
# camera axes (columns x, y, z) in Camera_animated's frame, and the camera's position offset in that frame
# (squashed metres): mean of 5 fitted samples, which scatter +-1.5 cm / +-4 deg (sway, breathing).
CAMERA_OFFSET = np.array([[0.992, 0.054, 0.117], [0.126, -0.235, -0.964], [-0.024, 0.971, -0.24]])
CAMERA_SHIFT = np.array([0.004, -0.0091, 0.0026])

PACK = "Weapon_root/Weapon_root_anim/weapon/pack_CAT/pack_root/"
CIGARETTE_CARRIER = PACK + "pack_cover001"
LIGHTER_CARRIER = PACK + "pack_cover00"


def q2m(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def trs(t, q, s):
    m = np.eye(4)
    m[:3, :3] = q2m(q) * s
    m[:3, 3] = t
    return m


class MeshData:
    def __init__(self, verts, tris, colors, normals=None, weights=None, bones=None, bind=None, bone_names=None):
        self.verts, self.tris, self.colors = verts, tris, colors
        self.weights, self.bones, self.bind, self.bone_names = weights, bones, bind, bone_names


def _texture_colors(mat_obj, uvs, tris):
    """Per-triangle albedo sampled at the triangle's UV centroid."""
    try:
        mat = mat_obj.read_typetree()
        tex = next(t[1]["m_Texture"] for t in mat["m_SavedProperties"]["m_TexEnvs"] if t[0] in ("_MainTex", "_BaseMap", "_Albedo"))
        img = mat_obj.assets_file.objects[tex["m_PathID"]].read().image.convert("RGB")
        arr = np.asarray(img, dtype=float) / 255
        h, w, _ = arr.shape
        uv = uvs[tris].mean(axis=1)
        px = np.clip((uv[:, 0] % 1) * (w - 1), 0, w - 1).astype(int)
        py = np.clip((1 - uv[:, 1] % 1) * (h - 1), 0, h - 1).astype(int)
        return arr[py, px]
    except Exception:
        return None


def load_hands(spt, folder):
    from UnityPy.helpers.MeshHelper import MeshHandler
    base = f"{spt}/{STREAMING}/hands/{folder}"
    path = next(os.path.join(base, f) for f in os.listdir(base) if f.endswith(".bundle") and "skin" in f)
    env = UnityPy.load(path)
    smr = next(o for o in env.objects if o.type.name == "SkinnedMeshRenderer").read_typetree()
    bone_paths = next(o.read_typetree()["_bonePaths"] for o in env.objects
                      if o.type.name == "MonoBehaviour" and "_bonePaths" in o.read_typetree())
    mesh_obj = next(o for o in env.objects if o.type.name == "Mesh" and o.path_id == smr["m_Mesh"]["m_PathID"])
    mesh = mesh_obj.read()
    h = MeshHandler(mesh)
    h.process()
    tree = mesh_obj.read_typetree()
    verts = np.array(h.m_Vertices, float).reshape(-1, 3)
    uvs = np.array(h.m_UV0, float).reshape(-1, 2) if h.m_UV0 else np.zeros((len(verts), 2))
    idx = np.array(h.m_IndexBuffer, int)
    tris, colors = [], []
    for i, sm in enumerate(tree["m_SubMeshes"]):
        first = sm["firstByte"] // (2 if h.m_Use16BitIndices else 4)
        t = idx[first:first + sm["indexCount"]].reshape(-1, 3)
        mat_obj = None
        if i < len(smr["m_Materials"]):
            pid = smr["m_Materials"][i]["m_PathID"]
            mat_obj = next((o for o in env.objects if o.path_id == pid), None)
        col = _texture_colors(mat_obj, uvs, t) if mat_obj is not None else None
        tris.append(t)
        colors.append(col if col is not None else np.tile([0.55, 0.45, 0.4], (len(t), 1)))
    weights = np.array([w for w in h.m_BoneWeights], float).reshape(len(verts), -1)
    bones = np.array([b for b in h.m_BoneIndices], int).reshape(len(verts), -1)
    bind = np.array([[[m[f"e{r}{c}"] for c in range(4)] for r in range(4)] for m in tree["m_BindPose"]])
    names = [p.split("/")[-1] for p in bone_paths]
    return MeshData(verts, np.vstack(tris), np.vstack(colors), weights=weights, bones=bones, bind=bind, bone_names=names)


def load_static_mesh(mesh_obj):
    from UnityPy.helpers.MeshHelper import MeshHandler
    h = MeshHandler(mesh_obj.read())
    h.process()
    verts = np.array(h.m_Vertices, float).reshape(-1, 3)
    tris = np.array(h.m_IndexBuffer, int).reshape(-1, 3)
    return verts, tris


def load_props(spt, bundle):
    """Cigarette parts (prefab layout from the bundle) and the Crickent lighter, in their carrier frames."""
    env = UnityPy.load(bundle)
    tf, go, mf, meshes = {}, {}, {}, {}
    for o in env.objects:
        n = o.type.name
        if n == "Transform":
            tf[o.path_id] = o.read_typetree()
        elif n == "GameObject":
            go[o.path_id] = o.read_typetree()
        elif n == "MeshFilter":
            t = o.read_typetree()
            mf[t["m_GameObject"]["m_PathID"]] = t["m_Mesh"]["m_PathID"]
        elif n == "Mesh":
            meshes[o.path_id] = o
    name = {pid: go[t["m_GameObject"]["m_PathID"]]["m_Name"] for pid, t in tf.items()}
    by_name = {name[pid]: (pid, t) for pid, t in tf.items()}
    color = {"Paper": (0.93, 0.92, 0.88), "Filter": (0.86, 0.55, 0.25), "Band": (0.85, 0.75, 0.4),
             "FilterStain": (0.7, 0.45, 0.2), "Ash": (0.45, 0.44, 0.42), "Scorch": (0.25, 0.2, 0.15), "Ember": (1.0, 0.35, 0.1)}
    parts = []
    root_pid, _ = by_name["SmokerCigarette"]
    for pid, t in tf.items():
        if t["m_Father"]["m_PathID"] != root_pid:
            continue
        gid = t["m_GameObject"]["m_PathID"]
        if gid not in mf or go[gid]["m_Name"] not in color:
            continue
        v, tri = load_static_mesh(meshes[mf[gid]])
        lp, lr, ls = (np.array([t[k][c] for c in ("xyz" if k != "m_LocalRotation" else "xyzw")], float)
                      for k in ("m_LocalPosition", "m_LocalRotation", "m_LocalScale"))
        m = trs(lp, lr, ls)
        v = (m[:3, :3] @ v.T).T + m[:3, 3]
        parts.append(("cigarette", go[gid]["m_Name"], v, tri, color[go[gid]["m_Name"]]))

    fpid, ft = by_name.get("Flame", (None, None))
    if ft is not None and ft["m_GameObject"]["m_PathID"] in mf:
        v, tri = load_static_mesh(meshes[mf[ft["m_GameObject"]["m_PathID"]]])
        lp, lr, ls = (np.array([ft[k][c] for c in ("xyz" if k != "m_LocalRotation" else "xyzw")], float)
                      for k in ("m_LocalPosition", "m_LocalRotation", "m_LocalScale"))
        m = trs(lp * LIGHTER_SCALE, lr, ls)
        global FLAME_BASE
        FLAME_BASE = lp * LIGHTER_SCALE
        parts.append(("flame", "Flame", (m[:3, :3] @ v.T).T + m[:3, 3], tri, (1.0, 0.75, 0.2)))
    crick = UnityPy.load(f"{spt}/{STREAMING}/{CRICKENT}")
    mrs = [o.read_typetree() for o in crick.objects if o.type.name == "MeshRenderer"]
    cmf = {o.read_typetree()["m_GameObject"]["m_PathID"]: o.read_typetree()["m_Mesh"]["m_PathID"] for o in crick.objects if o.type.name == "MeshFilter"}
    cmesh = {o.path_id: o for o in crick.objects if o.type.name == "Mesh"}
    for r in mrs:
        gid = r["m_GameObject"]["m_PathID"]
        if gid in cmf and cmf[gid] in cmesh:
            v, tri = load_static_mesh(cmesh[cmf[gid]])
            parts.append(("lighter", "Crickent", v * LIGHTER_SCALE, tri, (0.75, 0.12, 0.1)))
            break
    return parts


def bone_mats(pose, f, rest, names):
    """4x4 world matrices (prefab root frame) for each skin bone; non-rig bones ride the collarbone."""
    mats = {}
    for p in rest:
        T, R, S = pose.world(f, p)
        mats[p.split("/")[-1]] = trs(T, R, S)
    return mats


def twist_relax(pose, f, rest):
    """Approximate the game's TwistRelax: Forearm2/3 take 1/3 and 2/3 of the palm's twist about the forearm."""
    for side in "LR":
        f1 = rigfk.find(rest, f"Base Human{side}Forearm1")
        f2 = rigfk.find(rest, f"Base Human{side}Forearm2")
        f3 = rigfk.find(rest, f"Base Human{side}Forearm3")
        palm = rigfk.find(rest, f"Base Human{side}Palm")
        Rf1 = pose.world(f, f1)[1]
        Rp = pose.world(f, palm)[1]
        rel = rigfk.qmul(np.array([-Rf1[0], -Rf1[1], -Rf1[2], Rf1[3]]), Rp)
        a_local = np.array([-1.0, 0, 0])
        proj = np.dot(rel[:3], a_local) * a_local
        tw = rigfk.qnorm(np.array([*proj, rel[3]]))
        ang = 2 * math.degrees(math.atan2(np.linalg.norm(tw[:3]) * np.sign(np.dot(tw[:3], a_local) + 1e-12), tw[3]))
        # like the game's TwistRelax.Relax(): twist the forearm bones, keep the palm's world rotation
        for bone, share in ((f2, 1 / 3), (f3, 1 / 3)):
            ix = pose.idx.get((bone, 2))
            if ix is not None:
                q = rigfk.qnorm(pose.values[f, ix])
                pose.values[f, ix] = rigfk.qmul(q, rigfk.qaxis(a_local, ang * share))
        F3 = pose.world(f, f3, {})[1]
        ip = pose.idx.get((palm, 2))
        if ip is not None:
            pose.values[f, ip] = rigfk.qmul(np.array([-F3[0], -F3[1], -F3[2], F3[3]]), Rp)
    return pose


def skin(hands, mats):
    known = {n: mats[n] for n in hands.bone_names if n in mats}
    anchor_l, anchor_r = "Base HumanLCollarbone", "Base HumanRCollarbone"
    skinmats = np.zeros((len(hands.bone_names), 4, 4))
    for i, n in enumerate(hands.bone_names):
        if n in known:
            skinmats[i] = known[n] @ hands.bind[i]
        else:
            a = anchor_l if "HumanL" in n else anchor_r
            ai = hands.bone_names.index(a) if a in hands.bone_names else None
            skinmats[i] = mats[a] @ hands.bind[ai] if ai is not None else np.eye(4)
    v = np.c_[hands.verts, np.ones(len(hands.verts))]
    out = np.zeros((len(v), 3))
    for k in range(hands.weights.shape[1]):
        m = skinmats[hands.bones[:, k]]
        out += hands.weights[:, k:k + 1] * np.einsum("nij,nj->ni", m, v)[:, :3]
    return out


def camera(pose, f, rest):
    T, R, _ = pose.world(f, rigfk.find(rest, "Camera_animated"))
    return camera_from(T, R)


def camera_from(T, R):
    """(position, axes) of the game camera in the squashed prefab-root frame, from Camera_animated's pose."""
    m = q2m(R)
    axes = m @ CAMERA_OFFSET
    u, _, vt = np.linalg.svd(axes)
    return T * SQUASH + m @ CAMERA_SHIFT, u @ vt


def render(items, cam_pos, cam_axes, size=(1032, 432), label="", fov=None, squash=None):
    W, H = size
    aspect = W / H if fov is not None else ASPECT
    sq = SQUASH if squash is None else squash
    img = Image.new("RGB", size, (70, 74, 66))
    draw = ImageDraw.Draw(img)
    th = math.tan(math.radians(FOV if fov is None else fov) / 2)
    light = np.array([0.3, 0.8, -0.5])
    light /= np.linalg.norm(light)
    polys = []
    for verts, tris, colors in items:
        cs = (verts * sq - cam_pos) @ cam_axes
        tri = cs[tris]
        z = tri[:, :, 2].mean(1)
        keep = (tri[:, :, 2] > 0.02).all(1)
        n = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
        nn = np.linalg.norm(n, axis=1) + 1e-12
        n = n / nn[:, None]
        world_n = n @ cam_axes.T
        shade = 0.35 + 0.65 * np.clip(np.abs(world_n @ light), 0, 1)
        px = W / 2 + tri[:, :, 0] / (tri[:, :, 2] * th * aspect) * W / 2
        py = H / 2 - tri[:, :, 1] / (tri[:, :, 2] * th) * H / 2
        col = np.clip(colors * shade[:, None], 0, 1)
        for i in np.nonzero(keep)[0]:
            polys.append((tri[i, :, 2], [(px[i, 0], py[i, 0]), (px[i, 1], py[i, 1]), (px[i, 2], py[i, 2])], tuple((col[i] * 255).astype(int))))
    # per-pixel depth buffer (painter's sorting misorders the props' long thin triangles)
    zbuf = np.full((H, W), np.inf)
    cbuf = np.asarray(img, dtype=np.uint8).copy()
    for z, pts, c in polys:
        (x0, y0), (x1, y1), (x2, y2) = pts
        minx, maxx = max(int(min(x0, x1, x2)), 0), min(int(max(x0, x1, x2)) + 1, W)
        miny, maxy = max(int(min(y0, y1, y2)), 0), min(int(max(y0, y1, y2)) + 1, H)
        if minx >= maxx or miny >= maxy:
            continue
        den = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
        if abs(den) < 1e-9:
            continue
        xs, ys = np.meshgrid(np.arange(minx, maxx) + 0.5, np.arange(miny, maxy) + 0.5)
        a = ((y1 - y2) * (xs - x2) + (x2 - x1) * (ys - y2)) / den
        b = ((y2 - y0) * (xs - x2) + (x0 - x2) * (ys - y2)) / den
        inside = (a >= 0) & (b >= 0) & (a + b <= 1)
        if not inside.any():
            continue
        # perspective-correct depth (1/z is linear in screen space): z interpolated linearly put a card's big
        # back-face triangles behind matches 0.5 mm under them
        zz = 1.0 / (a / z[0] + b / z[1] + (1 - a - b) / z[2])
        sub = zbuf[miny:maxy, minx:maxx]
        win = inside & (zz < sub)
        sub[win] = zz[win]
        cbuf[miny:maxy, minx:maxx][win] = c
    img = Image.fromarray(cbuf)
    draw = ImageDraw.Draw(img)
    if label:
        draw.text((8, 6), label, fill=(255, 255, 0))
    return img


# --- the cigarette's true length --------------------------------------------------------------------------------
# The game squashes the hands prefab along its local Z (SQUASH), props included: a cigarette pointing into the view (in
# the lips) was drawn ~20% shorter than one held across it, so it seemed to grow as the hand took it from the mouth.
# The client (TrueLength.cs) undoes the squash on the cigarette every frame: a per-axis local scale, with the grip
# point CIG_ANCHOR left where the squashed carrier puts it (so it never slides in the fingers). The clips are authored
# with the same model: a cigarette-local point p on a carrier at root rotation R is at R @ cig_local(R, p).
CIG_ANCHOR = 0.029      # filter end -> where the V grip holds it (fingers touch ~1.3..3.4 cm since 2026-11-27); TrueLength.GripZ


def cig_scale(rot):
    """Per-axis local scale that makes the squashed cigarette its true size (TrueLength.Factors)."""
    m = q2m(rot)
    return np.array([1.0 / np.linalg.norm(SQUASH * m[:, i]) for i in range(3)])


def cig_local(rot, p):
    """Cigarette-local points (N x 3 or 3) -> carrier-local, with the true-length scale and the grip anchor."""
    k = cig_scale(rot)
    return np.asarray(p, float) * k + np.array([0.0, 0.0, CIG_ANCHOR * (1.0 - k[2])])


def cig_unlocal(rot, q):
    """The inverse of cig_local: carrier-local points -> cigarette-local (true units)."""
    k = cig_scale(rot)
    return (np.asarray(q, float) - np.array([0.0, 0.0, CIG_ANCHOR * (1.0 - k[2])])) / k


def prop_items(pose, f, rest, parts, cig_override=None):
    items = []
    for owner, name, v, tri, color in parts:
        carrier = CIGARETTE_CARRIER if owner == "cigarette" else LIGHTER_CARRIER
        if owner == "cigarette" and cig_override is not None:
            T, R, S = cig_override
        else:
            T, R, S = pose.world(f, carrier)
        m = trs(T, R, S)
        if owner == "cigarette":
            v = cig_local(R, v)
        items.append(((m[:3, :3] @ v.T).T + m[:3, 3], tri, np.tile(color, (len(tri), 1)), owner, name))
    return items


def frame_items(clip_values, chans, rest, parent, f, hands, parts, active):
    pose = rigfk.Pose(rest, parent, chans, clip_values.copy())
    twist_relax(pose, f, rest)
    mats = bone_mats(pose, f, rest, None)
    verts = skin(hands, mats)
    items = [(verts, hands.tris, hands.colors)]
    for v, tri, col, owner, name in prop_items(pose, f, rest, parts):
        if active(owner, f):
            items.append((v, tri, col))
    return pose, items


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    ap.add_argument("--bundle", required=True)
    ap.add_argument("--clip", required=True)
    ap.add_argument("--times", required=True, help="comma-separated seconds")
    ap.add_argument("--hands", default="hands_bear_tactical_long")
    ap.add_argument("--out", required=True)
    ap.add_argument("--cols", type=int, default=3)
    args = ap.parse_args()

    rest, parent = rigfk.load_rig(args.spt)
    pack = "Weapon_root/Weapon_root_anim/weapon/pack_CAT/pack_root/"
    extra = [pack + "pack_cover001/SmokerCigarette", pack + "pack_cover00/SmokerLighter",
             pack + "pack_cover00/SmokerLighter/Flame", pack + "pack_cover001/SmokerCigarette/Ember"]
    paths = rigfk.crc_paths(rest, extra=extra)
    env = UnityPy.load(args.bundle)
    tree = next(o.read_typetree() for o in env.objects if o.type.name == "AnimationClip" and o.read_typetree()["m_Name"] == args.clip)
    times, values = cliplib.decode(tree)
    chans = cliplib.channels(tree, paths)
    idx = {(p, a): ix for p, a, ix in chans}
    hands = load_hands(args.spt, args.hands)
    parts = load_props(args.spt, args.bundle)

    def active(owner, f):
        key = (extra[0] if owner == "cigarette" else extra[1], "active")
        return key not in idx or values[f, idx[key][0]] > 0.5

    frames = []
    for t in [float(x) for x in args.times.split(",")]:
        f = min(int(round(t * 30)), len(times) - 1)
        pose, items = frame_items(values, chans, rest, parent, f, hands, parts, active)
        cam_pos, cam_axes = camera(pose, f, rest)
        frames.append(render(items, cam_pos, cam_axes, label=f"{args.clip} {t:.2f}s"))
    cols = min(args.cols, len(frames))
    rows = (len(frames) + cols - 1) // cols
    W, H = frames[0].size
    sheet = Image.new("RGB", (W * cols, H * rows))
    for i, fr in enumerate(frames):
        sheet.paste(fr, ((i % cols) * W, (i // cols) * H))
    sheet.save(args.out)
    print(f"wrote {args.out}")


if __name__ == "__main__":
    main()
