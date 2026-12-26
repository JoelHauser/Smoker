"""Pictures of the lighters, in Blender: on their own, and in the gloves as a clip holds them.

    blender --background --python tools/art/lighter_render.py -- JOB.json

JOB: {"out": folder, "shots": [{"name", "size", "samples", "scene": hands.npz or none, "tools": [{"parts": [{"obj", "mats", "R", "T"}], "A", "b"}],
"eye", "look", "up", "fov"}]}. Without "eye" the camera is the game's: at the origin, looking along +z, 65 degrees high. Unity's axes throughout.
mats, by the obj's groups: {"colour": png, "tint", "game": how much it reflects} is the game's Bumped Specular (gloss in the colour's alpha, "normal":
png), {"colour", "tint", "gloss", "metal"} is Standard. Blender's light, not the game's: shape, texture and proportion. Back faces are magenta.
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

JOB = json.load(open(sys.argv[sys.argv.index("--") + 1], encoding="utf-8"))
OUT = os.path.abspath(JOB["out"])
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def u2b(p):
    return Vector((p[0], p[2], p[1]))


def image(path, data):
    im = bpy.data.images.load(os.path.abspath(path), check_existing=True)
    im.colorspace_settings.name = "Non-Color" if data else "sRGB"
    im.alpha_mode = "CHANNEL_PACKED"
    return im


def material(spec):
    m = bpy.data.materials.new("m")
    m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    out, bsdf = n["Material Output"], n["Principled BSDF"]
    tint = [t ** 2.2 for t in spec.get("tint", (1, 1, 1))] + [1]
    tex = None
    if spec.get("vertex"):
        a = n.new("ShaderNodeVertexColor")
        a.layer_name = "c"
        colour = a.outputs[0]
    elif spec.get("colour"):
        tex = n.new("ShaderNodeTexImage")
        tex.image = image(spec["colour"], False)
        mul = n.new("ShaderNodeMix")
        mul.data_type, mul.blend_type = "RGBA", "MULTIPLY"
        mul.inputs[0].default_value = 1
        l.new(tex.outputs[0], mul.inputs[6])
        mul.inputs[7].default_value = tint
        colour = mul.outputs[2]
    else:
        rgb = n.new("ShaderNodeRGB")
        rgb.outputs[0].default_value = tint
        colour = rgb.outputs[0]
    bump = None
    if spec.get("normal"):
        t = n.new("ShaderNodeTexImage")
        t.image = image(spec["normal"], True)
        bump = n.new("ShaderNodeNormalMap")
        l.new(t.outputs[0], bump.inputs[1])
    if "game" in spec:                       # diffuse, and the reflection the alpha lets through over it
        d, g, add = n.new("ShaderNodeBsdfDiffuse"), n.new("ShaderNodeBsdfGlossy"), n.new("ShaderNodeAddShader")
        l.new(colour, d.inputs[0])
        k = n.new("ShaderNodeMath")
        k.operation, k.inputs[1].default_value = "MULTIPLY", spec["game"]
        l.new(tex.outputs[1], k.inputs[0])
        c = n.new("ShaderNodeCombineColor")
        for i in range(3):
            l.new(k.outputs[0], c.inputs[i])
        l.new(c.outputs[0], g.inputs[0])
        g.inputs["Roughness"].default_value = 0.22
        if bump:
            l.new(bump.outputs[0], d.inputs["Normal"])
            l.new(bump.outputs[0], g.inputs["Normal"])
        l.new(d.outputs[0], add.inputs[0])
        l.new(g.outputs[0], add.inputs[1])
        shaded = add.outputs[0]
    else:
        l.new(colour, bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 1 - spec.get("gloss", 0.1)
        bsdf.inputs["Metallic"].default_value = spec.get("metal", 0.0)
        if bump:
            l.new(bump.outputs[0], bsdf.inputs["Normal"])
        shaded = bsdf.outputs[0]
    if spec.get("twosided"):
        l.new(shaded, out.inputs[0])
        return m
    e, mix, geo = n.new("ShaderNodeEmission"), n.new("ShaderNodeMixShader"), n.new("ShaderNodeNewGeometry")
    e.inputs[0].default_value = (1, 0, 1, 1)
    l.new(geo.outputs["Backfacing"], mix.inputs[0])
    l.new(shaded, mix.inputs[1])
    l.new(e.outputs[0], mix.inputs[2])
    l.new(mix.outputs[0], out.inputs[0])
    return m


def add(v, tris, mats, n=None, uv=None, slot=None, colours=None):
    me = bpy.data.meshes.new("o")
    # (the axes are mirrored: each triangle turned round, so a front stays a front)
    me.from_pydata([u2b(p) for p in v], [], [(int(a), int(c), int(b)) for a, b, c in tris])
    for s in mats:
        me.materials.append(material(s))
    loops = np.empty(len(me.loops), int)
    me.loops.foreach_get("vertex_index", loops)
    if uv is not None:
        me.uv_layers.new().data.foreach_set("uv", np.asarray(uv)[loops].ravel())
    if colours is not None:
        c = me.color_attributes.new("c", "FLOAT_COLOR", "CORNER")
        rgb = np.repeat(np.asarray(colours) ** 2.2, 3, axis=0)
        c.data.foreach_set("color", np.c_[rgb, np.ones(len(rgb))].ravel())
    if slot is not None:
        me.polygons.foreach_set("material_index", slot)
    me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool))
    if n is not None:
        me.normals_split_custom_set_from_vertices([u2b(x).normalized() for x in n])
    scene.collection.objects.link(bpy.data.objects.new("o", me))


def obj(path):
    v, vn, vt, f, slot, names = [], [], [], [], [], []
    for line in open(path):
        p = line.split()
        if not p:
            continue
        if p[0] in ("v", "vn", "vt"):
            {"v": v, "vn": vn, "vt": vt}[p[0]].append([float(x) for x in p[1:4]])
        elif p[0] == "g":
            names.append(p[1])
        elif p[0] == "f":
            f.append([int(x.split("/")[0]) - 1 for x in p[1:4]])
            slot.append(max(0, len(names) - 1))
    return np.array(v), np.array(vn), np.array(vt)[:, :2], np.array(f), slot


def lights(eye, look, up, power=1.0, dark=False):
    w = bpy.data.worlds.get("w") or bpy.data.worlds.new("w")
    scene.world = w
    w.use_nodes = True
    n, l = w.node_tree.nodes, w.node_tree.links
    if "sky" not in n:                       # a bright sky over dull ground: something for the metal and the plastic to mirror
        co, sep, ramp = n.new("ShaderNodeTexCoord"), n.new("ShaderNodeSeparateXYZ"), n.new("ShaderNodeValToRGB")
        ramp.name = "sky"
        l.new(co.outputs["Generated"], sep.inputs[0])
        r = n.new("ShaderNodeMapRange")
        r.inputs[1].default_value = -1
        l.new(sep.outputs[2], r.inputs[0])
        l.new(r.outputs[0], ramp.inputs[0])
        e = ramp.color_ramp.elements
        e[0].position, e[0].color = 0.44, (0.10, 0.095, 0.085, 1)
        e[1].position, e[1].color = 0.56, (0.62, 0.68, 0.76, 1)
        l.new(ramp.outputs[0], n["Background"].inputs[0])
    n["Background"].inputs[1].default_value = 0.8 * power
    eye, look = np.asarray(eye, float), np.asarray(look, float)
    f = (look - eye) / np.linalg.norm(look - eye)
    x = np.cross(up, f)
    x /= np.linalg.norm(x)
    y = np.cross(f, x)
    for side, high, back, size, e in ((-0.55, 0.75, -0.25, 0.25, 7.0), (0.8, 0.25, 0.1, 0.5, 2.5)):
        d = bpy.data.lights.new("a", "AREA")
        d.size, d.energy = size, e * power
        o = bpy.data.objects.new("a", d)
        at = look + x * side + y * high + f * back
        o.location = u2b(at)
        o.rotation_euler = (u2b(look) - u2b(at)).to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(o)


def shoot(shot):
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o)
    if shot.get("scene"):
        z = np.load(shot["scene"])
        for i in range(int(z["n"])):
            add(z[f"v{i}"], z[f"t{i}"], [{"vertex": True, "gloss": 0.25, "twosided": True}], colours=z[f"c{i}"])
        fit = (z["A"], z["b"])
    for tool in shot["tools"]:
        A, b = (np.asarray(tool["A"], float), np.asarray(tool["b"], float)) if "A" in tool else fit if shot.get("scene") else (np.eye(3), np.zeros(3))
        A = A * tool.get("scale", 1.0)
        for p in tool["parts"]:
            v, vn, vt, f, slot = obj(p["obj"])
            R, T = np.asarray(p.get("R", np.eye(3)), float), np.asarray(p.get("T", (0, 0, 0)), float)
            M = A @ R
            add(v @ M.T + A @ T + b, f, p["mats"], n=vn @ np.linalg.inv(M), uv=vt, slot=slot)
    eye, look, up = shot.get("eye", (0, 0, 0)), shot.get("look", (0, 0, 1)), shot.get("up", (0, 1, 0))
    lights(eye, shot.get("lit", look if shot.get("eye") else fit[1]), up, shot.get("power", 1.0))
    c = bpy.data.cameras.new("c")
    c.sensor_fit, c.angle, c.clip_start = "VERTICAL", math.radians(shot.get("fov", 65.0)), 0.005
    o = bpy.data.objects.new("c", c)
    f = (u2b(look) - u2b(eye)).normalized()
    x = f.cross(u2b(up)).normalized()
    y = x.cross(f)
    o.matrix_world = Matrix.Translation(u2b(eye)) @ Matrix((x, y, -f)).transposed().to_4x4()
    scene.collection.objects.link(o)
    scene.camera = o
    r = scene.render
    r.resolution_x, r.resolution_y = shot.get("size", (900, 700))
    r.use_border = r.use_crop_to_border = "crop" in shot
    if "crop" in shot:                       # (left, bottom, right, top, as shares of the picture)
        r.border_min_x, r.border_min_y, r.border_max_x, r.border_max_y = shot["crop"]
    scene.cycles.samples = shot.get("samples", 96)
    r.filepath = os.path.join(OUT, shot["name"] + ".png")
    bpy.ops.render.render(write_still=True)


def main():
    os.makedirs(OUT, exist_ok=True)
    scene.render.engine = "CYCLES"
    scene.cycles.use_denoising = True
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
    scene.view_settings.view_transform = "Standard"
    for shot in JOB["shots"]:
        if not JOB.get("only") or shot["name"] in JOB["only"]:
            shoot(shot)


main()
