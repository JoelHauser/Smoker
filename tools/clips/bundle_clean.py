"""Keeps a Smoker bundle down to what the mod owns: the authored animation clips, Unity's two shaders and three plain
carrier materials. bundle_clean.py IN OUT

The client builds the cigarette, the lighter and the exhale in code (PropKit.cs, from PropLayout.cs) and only needs the
bundle for the clips and for shaders it can't find in a built game: Standard (with and without _EMISSION) and
Legacy Shaders/Particles/Alpha Blended. Each carrier material is a bare material of one of those, no textures, no
colours of its own, listed in the container so AssetBundle.LoadAllAssets<Material> returns it:

    smoker_opaque     Standard
    smoker_glow       Standard, _EMISSION
    smoker_particles  Legacy Shaders/Particles/Alpha Blended

Everything else (prefabs and their parts, meshes, textures, other materials, the texture data file, any audio, clips
nothing uses) is removed, and the bundle's internal file gets the mod's own name so it can't clash with another
mod's bundle. Run by author.py on every build; idempotent.
"""
import hashlib
import sys

import UnityPy

CARRIERS = {
    # carrier name: (shader name, keywords)
    "smoker_opaque": ("Standard", []),
    "smoker_glow": ("Standard", ["_EMISSION"]),
    "smoker_particles": ("Legacy Shaders/Particles/Alpha Blended", []),
}
# clips the client never plays and the clip pipeline never builds on
UNUSED_CLIPS = {"smoker_smoke_2"}
KEEP_TYPES = {"AssetBundle", "AnimationClip", "Shader", "Material"}
CAB = "CAB-" + hashlib.md5(b"smoker.bundle").hexdigest()

NEUTRAL_COLORS = {"_Color": (1, 1, 1, 1), "_EmissionColor": (0, 0, 0, 1), "_TintColor": (0.5, 0.5, 0.5, 0.5)}
NEUTRAL_FLOATS = {"_Glossiness": 0.5, "_GlossMapScale": 1.0, "_Metallic": 0.0, "_BumpScale": 1.0, "_OcclusionStrength": 1.0}


def _serialized(env):
    return [f for f in env.file.files.values() if hasattr(f, "objects")]


def _name(obj):
    try:
        return obj.read_typetree().get("m_Name", "")
    except Exception:
        return ""


def _shader_names(sf):
    return {i: o.read_typetree()["m_ParsedForm"]["m_Name"] for i, o in sf.objects.items() if o.type.name == "Shader"}


def _carrier(tree, name, keywords):
    """A material reduced to its shader: no textures, neutral colours and floats, only the given keywords."""
    tree["m_Name"] = name
    props = tree["m_SavedProperties"]
    props["m_TexEnvs"] = [(k, {**v, "m_Texture": {"m_FileID": 0, "m_PathID": 0}, "m_Scale": {"x": 1.0, "y": 1.0},
                               "m_Offset": {"x": 0.0, "y": 0.0}}) for k, v in props["m_TexEnvs"]]
    props["m_Colors"] = [(k, dict(zip("rgba", NEUTRAL_COLORS.get(k, (1, 1, 1, 1))))) for k, _ in props["m_Colors"]]
    props["m_Floats"] = [(k, NEUTRAL_FLOATS.get(k, v)) for k, v in props["m_Floats"]]
    for key in ("m_ShaderKeywords", "m_ValidKeywords"):
        if key in tree:
            tree[key] = " ".join(keywords) if isinstance(tree[key], str) else list(keywords)
    if "m_InvalidKeywords" in tree:
        tree["m_InvalidKeywords"] = []
    if "m_LightmapFlags" in tree:
        tree["m_LightmapFlags"] = 2 if keywords else 4      # realtime emissive / emissive off
    tree["m_CustomRenderQueue"] = -1
    tree["stringTagMap"] = [] if "stringTagMap" in tree else tree.get("stringTagMap")
    return tree


def clean(env):
    """Strips the bundle in place. Returns a report dict."""
    files = _serialized(env)
    if len(files) != 1:
        sys.exit(f"expected one serialized file in the bundle, found {len(files)}")
    sf = files[0]
    shaders = _shader_names(sf)
    by_shader = {v: k for k, v in shaders.items()}
    for name, (shader, _) in CARRIERS.items():
        if shader not in by_shader:
            sys.exit(f"the bundle has no {shader} shader: can't make {name}")

    # pick the carriers: an existing carrier of that name, else the first material on the right shader with the right
    # emission keyword
    mats = {i: o for i, o in sf.objects.items() if o.type.name == "Material"}
    trees = {i: o.read_typetree() for i, o in mats.items()}
    chosen = {}
    for name, (shader, keywords) in CARRIERS.items():
        sid = by_shader[shader]
        named = [i for i, t in trees.items() if t["m_Name"] == name]
        if named:
            chosen[name] = named[0]
            continue
        emissive = "_EMISSION" in keywords
        fits = [i for i, t in trees.items() if t["m_Shader"]["m_PathID"] == sid and i not in chosen.values()
                and ("_EMISSION" in str(t.get("m_ShaderKeywords", "")) + str(t.get("m_ValidKeywords", ""))) == emissive]
        if not fits:
            sys.exit(f"no material on {shader} to make {name} from")
        chosen[name] = sorted(fits)[0]
    for name, i in chosen.items():
        mats[i].save_typetree(_carrier(trees[i], name, CARRIERS[name][1]))

    keep_mats = set(chosen.values())
    gone = [i for i, o in sf.objects.items()
            if o.type.name not in KEEP_TYPES
            or (o.type.name == "Material" and i not in keep_mats)
            or (o.type.name == "AnimationClip" and _name(o) in UNUSED_CLIPS)]
    removed = {}
    for i in gone:
        removed[sf.objects[i].type.name] = removed.get(sf.objects[i].type.name, 0) + 1
    gone = set(gone)

    bundle = next(o for o in sf.objects.values() if o.type.name == "AssetBundle")
    bt = bundle.read_typetree()
    entries, preload = [], []
    for name, info in bt["m_Container"]:
        if info["asset"]["m_FileID"] == 0 and (info["asset"]["m_PathID"] in gone or info["asset"]["m_PathID"] in keep_mats):
            continue
        a, n = info["preloadIndex"], info["preloadSize"]
        kept = [p for p in bt["m_PreloadTable"][a:a + n] if not (p["m_FileID"] == 0 and p["m_PathID"] in gone)]
        entries.append((name, {**info, "preloadIndex": len(preload), "preloadSize": len(kept)}))
        preload += kept
    for name, i in chosen.items():
        deps = [{"m_FileID": 0, "m_PathID": i}, {"m_FileID": 0, "m_PathID": by_shader[CARRIERS[name][0]]}]
        entries.append((f"assets/smoker/materials/{name}.mat",
                        {"preloadIndex": len(preload), "preloadSize": len(deps), "asset": {"m_FileID": 0, "m_PathID": i}}))
        preload += deps
    entries.sort(key=lambda kv: kv[0])
    bt["m_Container"], bt["m_PreloadTable"] = entries, preload
    bundle.save_typetree(bt)

    for i in gone:
        del sf.objects[i]
    sf.mark_changed()

    # the side files held texture pixels (and audio): nothing left points into them
    for name in [n for n in env.file.files if n.endswith(".resS") or n.endswith(".resource")]:
        del env.file.files[name]
        removed[name.rsplit(".", 1)[-1]] = 1

    # the serialized file under the mod's own name
    old = next(n for n, f in env.file.files.items() if f is sf)
    if old != CAB:
        env.file.files = {CAB if n == old else n: f for n, f in env.file.files.items()}
        sf.name = CAB
    env.file.mark_changed()
    return {"removed": removed, "carriers": {n: i for n, i in chosen.items()}, "file": CAB}


def check(env):
    """What a clean bundle may hold: (problems)."""
    problems = []
    names = list(env.file.files)
    if names != [CAB]:
        problems.append(f"files {names}, expected [{CAB}]")
    mats = []
    for o in env.objects:
        t = o.type.name
        if t not in KEEP_TYPES:
            problems.append(f"{t} {_name(o)!r} left")
        elif t == "Material":
            tree = o.read_typetree()
            mats.append(tree["m_Name"])
            if any(v["m_Texture"]["m_PathID"] for _, v in tree["m_SavedProperties"]["m_TexEnvs"]):
                problems.append(f"material {tree['m_Name']} still has a texture")
        elif t == "AnimationClip" and _name(o) in UNUSED_CLIPS:
            problems.append(f"clip {_name(o)} left")
    if sorted(mats) != sorted(CARRIERS):
        problems.append(f"materials {sorted(mats)}, expected {sorted(CARRIERS)}")
    return problems


if __name__ == "__main__":
    env = UnityPy.load(sys.argv[1])
    print(clean(env))
    data = env.file.save(packer="original")
    again = UnityPy.load(data)
    problems = check(again)
    if problems:
        sys.exit("not clean: " + "; ".join(problems))
    with open(sys.argv[2], "wb") as fh:
        fh.write(data)
    print(f"wrote {sys.argv[2]} ({len(data)} bytes), clean")
