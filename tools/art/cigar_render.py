"""Renders the cigars and boxes as the client builds them (OBJ from tools/art, textures from cigar_art.py), in Blender:

    blender --background --python tools/art/cigar_render.py -- OUT DIR [view ...]

Back faces are drawn bright magenta: any seen from outside is a triangle wound the wrong way or a hole. The shading is Blender's,
not the game's (gloss read as smoothness); it shows shape, texture and proportion.
"""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index("--") + 1:]
OUT, DIR, WANT = os.path.abspath(args[0]), os.path.abspath(args[1]), args[2:]
HERE = os.path.dirname(os.path.abspath(__file__))
ART = os.path.join(HERE, "..", "..", "src", "Smoker.Client", "Cigars", "Art")
J = json.load(open(os.path.join(OUT, "cigars.json"), encoding="utf-8"))
os.makedirs(DIR, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def u2b(p):
    """Unity's axes (left-handed, y up) to Blender's (z up)."""
    return Vector((p[0], p[2], p[1]))


SWAP = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))


def rot_x(deg):
    """Unity's AngleAxis(deg, right), as a Unity-space matrix."""
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return Matrix(((1, 0, 0, 0), (0, c, -s, 0), (0, s, c, 0), (0, 0, 0, 1)))


def rot_z(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return Matrix(((c, -s, 0, 0), (s, c, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))


def image(name, data):
    im = bpy.data.images.load(os.path.join(ART, name), check_existing=True)
    im.colorspace_settings.name = "Non-Color" if data else "sRGB"
    return im


def material(name, tint=(1, 1, 1)):
    key = f"{name}{tint}"
    if key in bpy.data.materials:
        return bpy.data.materials[key]
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    b = n["Principled BSDF"]
    c = n.new("ShaderNodeTexImage")
    c.image = image(name + "_color.jpg", False)
    mul = n.new("ShaderNodeMix")
    mul.data_type, mul.blend_type = "RGBA", "MULTIPLY"
    mul.inputs[0].default_value = 1
    l.new(c.outputs[0], mul.inputs[6])
    mul.inputs[7].default_value = (*[t ** 2.2 for t in tint], 1)
    l.new(mul.outputs[2], b.inputs["Base Color"])
    g = n.new("ShaderNodeTexImage")
    g.image = image(name + "_gloss.png", True)
    r = n.new("ShaderNodeMapRange")
    r.inputs[2].default_value, r.inputs[3].default_value, r.inputs[4].default_value = 0.47, 0.88, 0.24
    l.new(g.outputs[0], r.inputs[0])
    l.new(r.outputs[0], b.inputs["Roughness"])
    metal = n.new("ShaderNodeMapRange")
    metal.inputs[1].default_value, metal.inputs[2].default_value = 0.31, 0.36
    metal.inputs[4].default_value = 0.0 if "dozor" in name else 0.7
    l.new(g.outputs[0], metal.inputs[0])
    l.new(metal.outputs[0], b.inputs["Metallic"])
    t = n.new("ShaderNodeTexImage")
    t.image = image(name + "_normal.jpg", True)
    nm = n.new("ShaderNodeNormalMap")
    l.new(t.outputs[0], nm.inputs[1])
    l.new(nm.outputs[0], b.inputs["Normal"])
    out = n["Material Output"]
    e = n.new("ShaderNodeEmission")
    e.inputs[0].default_value = (1, 0, 1, 1)
    mix, geo = n.new("ShaderNodeMixShader"), n.new("ShaderNodeNewGeometry")
    l.new(geo.outputs["Backfacing"], mix.inputs[0])
    l.new(b.outputs[0], mix.inputs[1])
    l.new(e.outputs[0], mix.inputs[2])
    l.new(mix.outputs[0], out.inputs[0])
    return m


MESHES = {}


def mesh(name):
    if name in MESHES:
        return MESHES[name]
    v, vn, vt, f, sub = [], [], [], [], -1
    for line in open(os.path.join(OUT, name + ".obj")):
        p = line.split()
        if p[0] == "v":
            v.append(u2b([float(x) for x in p[1:4]]))
        elif p[0] == "vn":
            vn.append(u2b([float(x) for x in p[1:4]]))
        elif p[0] == "vt":
            vt.append((float(p[1]), float(p[2])))
        elif p[0] == "g":
            sub += 1
        elif p[0] == "f":
            a, b, c = (int(x) - 1 for x in p[1:4])
            f.append((a, c, b, sub))         # (the axes are mirrored: turned round, so a front stays a front)
    m = bpy.data.meshes.new(name)
    m.from_pydata(v, [], [t[:3] for t in f])
    uv = m.uv_layers.new()
    for poly, t in zip(m.polygons, f):
        poly.material_index, poly.use_smooth = t[3], True
        for li, vi in zip(poly.loop_indices, poly.vertices):
            uv.data[li].uv = vt[vi]
    m.normals_split_custom_set_from_vertices([x.normalized() for x in vn])
    MESHES[name] = m
    return m


def add(name, mats, unity=Matrix.Identity(4)):
    me = mesh(name)
    if not me.materials:
        for x in mats:
            me.materials.append(x)
    o = bpy.data.objects.new(name, me)
    o.matrix_world = SWAP @ unity @ SWAP
    scene.collection.objects.link(o)
    return o


def cigar(kind, unity, form=""):
    p = J["cigars"][kind]
    return add(f"cigar_{kind}{form}", [material("leaf", tuple(p["wrapper"])), material("trim_" + kind)], unity)


def box(name, lid=0.0, left=None, at=Matrix.Identity(4), out=None):
    b = J["boxes"][name]
    mat = [material("box_" + name)]
    add(f"box_{name}_body", mat, at)
    add(f"box_{name}_lid", mat, at @ Matrix.Translation(b["hinge"]) @ rot_x(lid))
    left = len(b["slots"]) if left is None else left
    for i in range(left):
        cigar(b["cigar"], at @ Matrix.Translation(b["slots"][i]) @ rot_z(b["rolls"][i]), "_box")
    if out is not None:
        x, y, z, tip = b["extract"][out]
        cigar(b["cigar"], at @ Matrix.Translation((x, y, z)) @ rot_x(tip))


def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)


def light(power=1.0):
    w = bpy.data.worlds.get("w") or bpy.data.worlds.new("w")
    scene.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.46, 0.52, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.75 * power
    for at, size, e in (((-0.6, -0.5, 0.9), 0.35, 11), ((0.7, 0.3, 0.6), 0.6, 4)):
        l = bpy.data.lights.new("a", "AREA")
        l.size, l.energy = size, e * power
        o = bpy.data.objects.new("a", l)
        o.location = at
        o.rotation_euler = (-Vector(at)).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(o)


def shoot(name, eye, look, fov=30.0, size=(1100, 800), up=None):
    """eye and look in Unity's axes; fov vertical, as the game's."""
    c = bpy.data.cameras.new("c")
    c.sensor_fit, c.angle, c.clip_start = "VERTICAL", math.radians(fov), 0.005
    o = bpy.data.objects.new("c", c)
    scene.collection.objects.link(o)
    o.location = u2b(eye)
    o.rotation_euler = (u2b(look) - u2b(eye)).to_track_quat("-Z", "Y").to_euler()
    scene.camera = o
    scene.render.resolution_x, scene.render.resolution_y = size
    scene.render.filepath = os.path.join(DIR, name + ".png")
    bpy.ops.render.render(write_still=True)


def setup():
    scene.render.engine = "CYCLES"
    scene.cycles.samples, scene.cycles.use_denoising = 64, True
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


T = Matrix.Translation
VIEWS = {
    "cigar_side": lambda: (cigar("robusto", T((0, 0, 0))), cigar("panetela", T((0.032, 0, 0.004))), shoot("cigar_side", (0.17, 0.17, 0.055), (0.012, 0, 0.062), 33, (1300, 700))),
    "cigar_head": lambda: (cigar("robusto", T((0, 0, 0))), cigar("robusto", T((0.03, 0, 0)), "_cut"), shoot("cigar_head", (0.03, 0.09, -0.085), (0.015, 0, 0.024), 30)),
    "cigar_foot": lambda: (cigar("robusto", T((0, 0, 0))), cigar("panetela", T((0.03, 0, 0.01))), shoot("cigar_foot", (0.03, 0.06, 0.225), (0.014, 0, 0.110), 27)),
    "gavan_shut": lambda: (box("gavan"), shoot("gavan_shut", (-0.17, 0.27, -0.33), (0, 0.02, 0), 27)),
    "gavan_open": lambda: (box("gavan", 105), shoot("gavan_open", (0.09, 0.32, -0.40), (0, 0.075, 0.03), 32)),
    "gavan_part": lambda: (box("gavan", 105, 7), shoot("gavan_part", (-0.05, 0.38, -0.25), (0, 0.04, 0.01), 28)),
    "gavan_empty": lambda: (box("gavan", 105, 0), shoot("gavan_empty", (0.10, 0.38, -0.25), (0, 0.04, 0.01), 28)),
    "gavan_back": lambda: (box("gavan", 60), shoot("gavan_back", (0.22, 0.20, 0.36), (0, 0.06, 0.02), 31)),
    "gavan_take": lambda: (box("gavan", 105, 9, out=13), shoot("gavan_take", (0.16, 0.30, -0.40), (0, 0.075, 0.0), 34)),
    "gavan_clasp": lambda: (box("gavan", 12), shoot("gavan_clasp", (0.05, 0.10, -0.19), (0, 0.045, -0.067), 20)),
    "dozor_shut": lambda: (box("dozor"), shoot("dozor_shut", (-0.14, 0.24, -0.26), (0, 0.005, 0), 27)),
    "dozor_open": lambda: (box("dozor", 105, 4), shoot("dozor_open", (0.07, 0.27, -0.32), (0, 0.045, 0.03), 31)),
}
if __name__ == "__main__":
    setup()
    for view, build in VIEWS.items():
        if not WANT or view in WANT:
            clear()
            light()
            build()
