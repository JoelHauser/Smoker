"""The golden cigar beside the golden cigarette, in Blender, from the sheets as the game gets them (Cigars/Baked):

    dotnet run -c Release --project tools/art -- cigars CIGARS ; dotnet run -c Release --project tools/art -- ART
    python tools/art/cigar_gold_render.py unpack CIGARS ART WORK [BAKED]
    blender --background --python tools/art/cigar_gold_render.py -- CIGARS ART WORK OUT [view ...]

Gold as golden_render.py has it: the Zibbo's specular colour, the sheets' alpha its gloss and how much it mirrors, a little of the albedo. Not the
game's shader, cubemap or lamps: for the design, the relief and how the two compare, not for how bright it is in a raid.
"""
import json
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SHEETS = ("leaf_gold", "leaf_gold_n", "trim_gold", "trim_gold_n", "leaf", "leaf_n", "trim_robusto", "trim_robusto_n", "trim_panetela", "trim_panetela_n")


def unpack(art, work, baked):
    """The baked sheets and the cigarette's drawn ones as pictures Blender reads: colour, gloss, normal."""
    import gzip
    import struct
    import numpy as np
    from PIL import Image
    sys.path.insert(0, HERE)
    from cigar_bake import decode, turned
    os.makedirs(work, exist_ok=True)

    def put(name, a, normal):
        a = np.clip(a, 0, 255).astype(np.uint8)
        if normal:                                      # x in the alpha, y in green
            x, y = a[..., 3] / 127.5 - 1, a[..., 1] / 127.5 - 1
            z = np.sqrt(np.clip(1 - x * x - y * y, 0, 1))
            Image.fromarray(np.clip(np.stack([x, y, z], -1) * 127.5 + 127.5, 0, 255).astype(np.uint8)[::-1]).save(f"{work}/{name}.png")
        else:
            Image.fromarray(a[::-1, :, :3]).save(f"{work}/{name}.png")
            Image.fromarray(a[::-1, :, 3]).save(f"{work}/{name}_gloss.png")
    for name in SHEETS:
        path = f"{baked}/{name}.dxt.gz"
        if os.path.exists(path):
            raw = gzip.open(path).read()
            w, h, _ = struct.unpack("<3i", raw[4:16])
            first = raw[16:16 + w * h]
            put(name, decode(turned(first, h, w) if raw[:4] == b"SCD2" else first, w, h), name.endswith("_n"))
    for f in os.listdir(art):
        if f.startswith(("paper_gold_game", "paper_gold_normal", "filter_gold_game")):
            name, size = f[:-5].rsplit("_", 1)
            w, h = map(int, size.split("x"))
            put({"paper_gold_game": "cig", "paper_gold_normal": "cig_n", "filter_gold_game": "cigfilter"}[name],
                np.fromfile(f"{art}/{f}", np.uint8).reshape(h, w, 4), "normal" in name)


if len(sys.argv) > 1 and sys.argv[1] == "unpack":
    unpack(sys.argv[3], sys.argv[4], sys.argv[5] if len(sys.argv) > 5 else os.path.join(HERE, "..", "..", "src", "Smoker.Client", "Cigars", "Baked"))
    sys.exit()

import bmesh
import bpy
from mathutils import Matrix, Vector

CIGARS, ART, WORK, OUT, *WANT = [os.path.abspath(a) if i < 4 else a for i, a in enumerate(sys.argv[sys.argv.index("--") + 1:])]
J = json.load(open(os.path.join(CIGARS, "cigars.json"), encoding="utf-8"))
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
F0 = [c ** 2.2 for c in (1.0, 0.794, 0.426)]              # the Gold Zibbo's _SpecColor
SWAP = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))


def picture(name, data):
    im = bpy.data.images.load(os.path.join(WORK, name + ".png"), check_existing=True)
    im.colorspace_settings.name = "Non-Color" if data else "sRGB"
    return im


def material(name, normal=None, metal=True, tint=1.0):
    key = f"{name}|{metal}|{tint}"
    if key in bpy.data.materials:
        return bpy.data.materials[key]
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    n.remove(n["Principled BSDF"])

    def tex(name, data):
        t = n.new("ShaderNodeTexImage")
        t.image = picture(name, data)
        return t.outputs[0]

    def maths(op, a, b):
        x = n.new("ShaderNodeMath")
        x.operation = op
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)):
                x.inputs[i].default_value = v
            else:
                l.new(v, x.inputs[i])
        return x.outputs[0]
    gloss = tex(name + "_gloss", True)
    rough = maths("MAXIMUM", maths("MULTIPLY", maths("POWER", maths("SUBTRACT", 1.0, gloss), 2.2), 0.62), 0.05)
    strength = maths("MINIMUM", maths("MAXIMUM", maths("DIVIDE", gloss, 0.42), 0.05), 1.4)
    shine, dull, add = n.new("ShaderNodeBsdfGlossy"), n.new("ShaderNodeBsdfDiffuse"), n.new("ShaderNodeAddShader")
    tinted = n.new("ShaderNodeVectorMath")
    tinted.operation = "SCALE"
    tinted.inputs[0].default_value = F0 if metal else (0.10, 0.10, 0.10)
    l.new(strength, tinted.inputs["Scale"])
    l.new(tinted.outputs[0], shine.inputs["Color"])
    l.new(maths("POWER", rough, 0.5), shine.inputs["Roughness"])       # (Cycles squares it)
    mul = n.new("ShaderNodeVectorMath")
    mul.operation = "SCALE"
    mul.inputs["Scale"].default_value = tint * (0.45 if metal else 1.0)
    l.new(tex(name, False), mul.inputs[0])
    l.new(mul.outputs[0], dull.inputs["Color"])
    if normal:
        nm = n.new("ShaderNodeNormalMap")
        l.new(tex(normal, True), nm.inputs[1])
        l.new(nm.outputs[0], shine.inputs["Normal"])
        l.new(nm.outputs[0], dull.inputs["Normal"])
    l.new(shine.outputs[0], add.inputs[0])
    l.new(dull.outputs[0], add.inputs[1])
    l.new(add.outputs[0], n["Material Output"].inputs[0])
    return m


def plain(name, colour, glow=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*colour, 1)
    b.inputs["Roughness"].default_value = 0.9
    b.inputs["Emission Color"].default_value = (1.0, 0.16, 0.02, 1)
    b.inputs["Emission Strength"].default_value = glow
    return m


def mesh(name):
    v, vn, vt, f, sub = [], [], [], [], -1
    for line in open(os.path.join(CIGARS, name + ".obj")):
        p = line.split()
        if p[0] == "v":
            v.append([float(x) for x in p[1:4]])
        elif p[0] == "vn":
            vn.append([float(x) for x in p[1:4]])
        elif p[0] == "vt":
            vt.append((float(p[1]), float(p[2])))
        elif p[0] == "g":
            sub += 1
        elif p[0] == "f":
            f.append((*(int(x) - 1 for x in p[1:4]), max(sub, 0)))
    return v, vn, vt, f


def add(parts, mats, at, roll):
    v, vn, vt, f = parts
    m = bpy.data.meshes.new("m")
    m.from_pydata([(x, z, y) for x, y, z in v], [], [(a, c, b) for a, b, c, _ in f])       # (Unity's axes, mirrored: wound the other way)
    uv = m.uv_layers.new()
    for poly, t in zip(m.polygons, f):
        poly.material_index, poly.use_smooth = t[3], True
        for li, vi in zip(poly.loop_indices, poly.vertices):
            uv.data[li].uv = vt[vi]
    m.normals_split_custom_set_from_vertices([Vector((x, z, y)).normalized() for x, y, z in vn])
    for x in mats:
        m.materials.append(x)
    o = bpy.data.objects.new("o", m)
    c, s = math.cos(math.radians(roll)), math.sin(math.radians(roll))
    turn = Matrix(((c, -s, 0, 0), (s, c, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
    o.matrix_world = SWAP @ at @ turn @ SWAP
    scene.collection.objects.link(o)


def cigar(kind, at, roll=0.0, look="new", cut=False, burnt=0.0):
    """look: new, old (the leaf_gold it had, its trim an ordinary one's), plain. burnt: of its length, from the foot."""
    p = J["cigars"][kind]
    v, vn, vt, f = mesh(f"cigar_{kind}{'_cut' if cut else ''}")
    if burnt:
        end = p["length"] * (1 - burnt)
        body = [i for i in range(len(v)) if v[i][2] > p["cap"] + 1e-5]
        along = [i for i in sorted({i for t in f if t[3] == 0 for i in t[:3]}) if i in set(body)]
        for i in along:                                  # the wrapper cropped as CigaretteBurn does: its map stays where it was
            z = v[i][2]
            nz = p["cap"] + (z - p["cap"]) * (end - p["cap"]) / (p["length"] - p["cap"])
            v[i], vt[i] = [v[i][0], v[i][1], nz], (vt[i][0], (nz - p["cap"]) / (p["length"] - p["cap"]))
        for i in range(len(v)):
            if i not in along and v[i][2] > p["length"] - 0.002:
                v[i] = [*v[i][:2], v[i][2] - (p["length"] - end)]
        scale = p["radius"] / 0.0039
        for part, m in (("char", plain("char", (0.012, 0.009, 0.007))), ("coal", plain("coal", (0.02, 0.015, 0.012), 1.5)), ("ash", plain("ash", (0.40, 0.39, 0.37)))):
            a = mesh(f"lit_200_{part}")
            add(([[x * scale, y * scale, z * scale + end] for x, y, z in a[0]], *a[1:3], [(*t[:3], 0) for t in a[3]]), [m], at, roll)
    if look == "plain":
        mats = [material("leaf", "leaf_n", False, 0.85), material("trim_" + kind, f"trim_{kind}_n", False)]
    elif look == "old":
        mats = [material("old_leaf_gold", "leaf_n"), material("trim_" + kind, f"trim_{kind}_n", False)]
    else:
        mats = [material("leaf_gold", "leaf_gold_n"), material("trim_gold", "trim_gold_n")]
    add((v, vn, vt, f), mats, at, roll)


def cigarette(at, roll=0.0):
    R, joint, end, n = 0.0039, 0.0282, 0.0772, 64

    def tube(a, b):
        v, vn, vt, f = [], [], [], []
        for i in range(n + 1):
            t = 2 * math.pi * i / n
            for j, z in enumerate((a, b)):
                v.append((R * math.cos(t), R * math.sin(t), z))
                vn.append((math.cos(t), math.sin(t), 0))
                vt.append((i / n, j))
        for i in range(n):
            q = 2 * i
            f += [(q, q + 2, q + 3, 0), (q, q + 3, q + 1, 0)]
        return v, vn, vt, f
    add(tube(joint, end), [material("cig", "cig_n")], at, roll)
    add(tube(0, joint), [material("cigfilter")], at, roll)
    for z, c in ((0.0, (0.45, 0.33, 0.14)), (end, (0.20, 0.10, 0.04))):
        v = [(0, 0, z)] + [(R * math.cos(2 * math.pi * i / n), R * math.sin(2 * math.pi * i / n), z) for i in range(n + 1)]
        side = 1 if z else -1
        add((v, [(0, 0, side)] * len(v), [(0, 0)] * len(v), [((0, i, i + 1, 0) if z else (0, i + 1, i, 0)) for i in range(1, n + 1)]), [plain(f"end{side}", c)], at, roll)


def surroundings(kind):
    """What the metal mirrors: a room with a window and a strip lamp, or out of doors."""
    w = bpy.data.worlds.get(kind)
    if not w:
        import numpy as np
        W, H = 512, 256
        y, x = np.mgrid[0:H, 0:W] + 0.5
        el, az = (y / H - 0.5) * math.pi, (x / W - 0.5) * 2 * math.pi
        up = np.sin(el)
        soft = lambda a, b, v: np.clip((v - a) / (b - a), 0, 1)
        if kind == "room":
            c = np.where((up > 0)[..., None], np.array([0.13, 0.125, 0.115]), np.array([0.055, 0.045, 0.036])) * (0.8 + 0.4 * np.abs(up))[..., None]
            c = c * (1 - 0.55 * ((np.abs((az * 1.7) % 1.0 - 0.5) < 0.2) & (np.abs(el) < 0.35)))[..., None]          # shelves and doorways
            window = soft(0.62, 0.55, np.abs(az + 1.5)) * soft(0.42, 0.36, np.abs(el - 0.35)) * (np.abs((az + 1.5) % 0.4 - 0.2) > 0.02)
            strip = soft(0.10, 0.07, np.abs(np.cos(el) * np.sin(az - 0.6))) * (el > 0.9)
            c = c + window[..., None] * np.array([2.6, 2.8, 3.1]) + strip[..., None] * np.array([6.0, 5.6, 4.8])
        else:
            sky = np.array([0.45, 0.60, 0.85]) * (0.6 + 0.9 * np.clip(up, 0, 1))[..., None] + np.array([0.7, 0.68, 0.62]) * np.exp(-np.abs(up) * 7)[..., None]
            c = np.where((up > 0.02 + 0.10 * np.abs(np.sin(az * 3) * np.sin(az * 7.3 + 1)))[..., None], sky, np.array([0.10, 0.10, 0.06]) * (1 + 0.5 * np.sin(az * 9))[..., None])
        im = bpy.data.images.new(kind, W, H, float_buffer=True)
        im.pixels.foreach_set(np.dstack([c, np.ones((H, W))]).astype(np.float32).ravel())
        w = bpy.data.worlds.new(kind)
        w.use_nodes = True
        e = w.node_tree.nodes.new("ShaderNodeTexEnvironment")
        e.image = im
        w.node_tree.links.new(e.outputs[0], w.node_tree.nodes["Background"].inputs[0])
    scene.world = w
    for at, size, e in ((((-0.35, -0.45, 0.75), 0.05, 2.6), ((0.6, 0.2, 0.5), 0.4, 1.0)) if kind == "room" else (((0.5, -0.6, 0.9), 0.03, 9.0),)):
        l = bpy.data.lights.new("a", "AREA")
        l.size, l.energy = size, e
        o = bpy.data.objects.new("a", l)
        o.location = at
        o.rotation_euler = (-Vector(at)).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(o)


def shoot(name, eye, look, fov, size):
    c = bpy.data.cameras.new("c")
    c.sensor_fit, c.angle, c.clip_start = "VERTICAL", math.radians(fov), 0.005
    o = bpy.data.objects.new("c", c)
    scene.collection.objects.link(o)
    o.location = (eye[0], eye[2], eye[1])
    look = Vector((look[0], look[2], look[1]))
    o.rotation_euler = (look - o.location).to_track_quat("-Z", "Y").to_euler()
    scene.camera = o
    scene.render.film_transparent = False
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)


def lying(x, y, z=0.0, tilt=0.0):
    """Its axis along the picture (Unity's x), the mouth end at x, tilted up."""
    a = math.radians(tilt)
    c, s = math.cos(a), math.sin(a)
    return Matrix(((0, -s, c, x), (0, c, s, y), (-1, 0, 0, z), (0, 0, 0, 1)))


def fov_of(px):
    """What a picture px tall shows at the game's own size: 65 degrees over 1440."""
    return 2 * math.degrees(math.atan(px / 1440 * math.tan(math.radians(32.5))))


STAMP = -90                       # its stamp to the eye


def row(look_a, look_b, roll=0):
    """Four one under another, facing the eye."""
    cigarette(lying(0.038, 0.050) @ Matrix.Rotation(math.pi, 4, "Y"), STAMP)
    cigar("robusto", lying(-0.062, 0.028), roll, look_a)
    cigar("robusto", lying(-0.062, 0.002), roll, look_b, cut=True)
    cigar("panetela", lying(-0.057, -0.020), roll, look_b)
    cigar("robusto", lying(-0.062, -0.042), roll, look_b, cut=True, burnt=0.30)


FRONT = lambda name, dist, px, w: shoot(name, (0.0, 0.004, -dist), (0.0, 0.004, 0.0), fov_of(px), (w, px))
VIEWS = {
    "all": lambda: (row("old", "new", -62), shoot("all", (0.0, 0.004, -0.30), (0, 0.004, 0), 23.5, (1500, 1250))),
    "fp": lambda: (row("old", "new", -62), FRONT("fp", 0.22, 700, 900)),
    "close": lambda: (cigar("robusto", lying(-0.045, 0, 0, 4), 15, cut=True), shoot("close", (0.0, 0.035, -0.10), (0.0, 0.0, 0), 34, (1500, 800))),
    "back": lambda: (cigar("robusto", lying(-0.07, 0.013, 0, 4), 150), cigar("panetela", lying(-0.066, -0.013, 0, 4), 70), shoot("back", (0.0, 0.035, -0.17), (0.0, 0.0, 0), 25, (1500, 800))),
    "ends": lambda: (cigar("robusto", Matrix.Translation((-0.027, 0, 0)), 0), cigar("robusto", Matrix.Translation((0.0, 0, 0)), 0, cut=True), cigar("panetela", Matrix.Translation((0.025, 0, 0)), 0),
                     shoot("ends", (0.0, 0.065, -0.085), (0.0, 0, 0.012), 34, (1500, 800))),
    "foot": lambda: (cigar("robusto", Matrix.Translation((-0.027, 0, 0)), 0, burnt=0.3), cigar("robusto", Matrix.Translation((0.0, 0, 0)), 0), cigar("panetela", Matrix.Translation((0.025, 0, 0)), 0),
                     shoot("foot", (0.0, 0.065, 0.205), (0.0, 0, 0.107), 34, (1500, 800))),
}
scene.render.engine = "CYCLES"
scene.cycles.samples, scene.cycles.use_denoising = 96, False
prefs = bpy.context.preferences.addons["cycles"].preferences
for kind in ("OPTIX", "CUDA"):
    try:
        prefs.compute_device_type = kind
        prefs.get_devices()
        for d in prefs.devices:
            d.use = d.type == kind
        if any(d.use for d in prefs.devices):
            scene.cycles.device = "GPU"
            break
    except TypeError:
        continue
scene.view_settings.view_transform = "AgX"
for view in WANT or VIEWS:
    for light in ("room", "outside"):
        for o in list(bpy.data.objects):
            bpy.data.objects.remove(o)
        surroundings(light)
        VIEWS[view]()
        os.replace(os.path.join(OUT, view + ".png"), os.path.join(OUT, f"{view}_{light}.png"))
