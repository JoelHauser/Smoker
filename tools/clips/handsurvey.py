"""Every first-person hands mesh the game has (one per top: gloved, fingerless, bare), skinned in the same pose and
measured where props touch them: each finger segment's skin distance from its bone line (the glove's thickness) and
where each distal segment's skin ends along the bone. The tool clips are fitted to the thickest skin of all (so no top
clips) and checked for the gap the thinnest leaves (so no top floats far off its tool).

    python -I tools/clips/handsurvey.py --spt C:/HUH --bundle unity/Build/smoker.bundle --out hands.json

Writes per variant and the envelope ({"max": .., "min": ..}) per segment, in metres.
"""
import argparse
import json
import os
import sys

import numpy as np
import UnityPy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import choreo  # noqa: E402
import cliplib  # noqa: E402
import preview  # noqa: E402
import rigfk  # noqa: E402

HANDS = "EscapeFromTarkov_Data/StreamingAssets/Windows/assets/content/hands"
SEGS = [f"{s}{choreo.FINGERS[d]}{j}" for s in "LR" for d in range(1, 6) for j in (1, 2, 3)]


def load_all_skins(path):
    """Every skinned mesh in a hands bundle, merged (some tops split hands and sleeves)."""
    from UnityPy.helpers.MeshHelper import MeshHandler
    env = UnityPy.load(path)
    paths = None
    for o in env.objects:
        if o.type.name == "MonoBehaviour":
            try:
                t = o.read_typetree()
            except Exception:
                continue
            if "_bonePaths" in t:
                paths = t["_bonePaths"]
                break
    meshes = {o.path_id: o for o in env.objects if o.type.name == "Mesh"}
    out = []
    for o in env.objects:
        if o.type.name != "SkinnedMeshRenderer":
            continue
        smr = o.read_typetree()
        mo = meshes.get(smr["m_Mesh"]["m_PathID"])
        if mo is None:
            continue
        h = MeshHandler(mo.read())
        h.process()
        tree = mo.read_typetree()
        v = np.array(h.m_Vertices, float).reshape(-1, 3)
        if not h.m_BoneWeights:
            continue
        w = np.array(h.m_BoneWeights, float).reshape(len(v), -1)
        b = np.array(h.m_BoneIndices, int).reshape(len(v), -1)
        bind = np.array([[[m[f"e{r}{c}"] for c in range(4)] for r in range(4)] for m in tree["m_BindPose"]])
        # the renderer's own bones, by name (each SMR lists its bone transforms)
        names = []
        for bp in smr["m_Bones"]:
            try:
                tf = env.assets[0].objects[bp["m_PathID"]] if False else next(x for x in env.objects if x.path_id == bp["m_PathID"])
                go = tf.read_typetree()["m_GameObject"]["m_PathID"]
                names.append(next(x for x in env.objects if x.path_id == go).read_typetree()["m_Name"])
            except StopIteration:
                names.append("?")
        if paths is not None and (not names or "?" in names) and len(paths) == len(bind):
            names = [p.split("/")[-1] for p in paths]
        out.append(preview.MeshData(v, None, None, weights=w, bones=b, bind=bind, bone_names=names))
    return out


def label_of(n):
    for side in "LR":
        if f"Human{side}Digit" in n:
            return f"{side}{choreo.FINGERS[int(n[-2])]}{n[-1]}"
        if f"Human{side}Palm" in n:
            return f"{side}palm"
    return "arm"


def measure(mats, pose, rest, meshes):
    res = {}
    for m in meshes:
        V = preview.skin(m, mats)
        dom = m.bones[np.arange(len(V)), np.argmax(m.weights, axis=1)]
        labels = np.array([label_of(m.bone_names[i]) if i < len(m.bone_names) else "arm" for i in dom])
        for side in "LR":
            for d in range(1, 6):
                for j in (1, 2, 3):
                    lab = f"{side}{choreo.FINGERS[d]}{j}"
                    sel = labels == lab
                    if sel.sum() < 8:
                        continue
                    b0 = rigfk.find(rest, f"Base Human{side}Digit{d}{j}")
                    T0, R0 = pose.world(0, b0)[:2]
                    if j < 3:
                        T1 = pose.world(0, rigfk.find(rest, f"Base Human{side}Digit{d}{j + 1}"))[0]
                    else:
                        T1 = T0 + rigfk.qrot(R0, rest[b0][0])
                    ab = T1 - T0
                    L = np.linalg.norm(ab)
                    p = V[sel]
                    u = (p - T0) @ ab / (L * L)
                    dist = np.linalg.norm(p - (T0 + np.outer(np.clip(u, 0, 1), ab)), axis=1)
                    r = res.setdefault(lab, {"radius": [], "end": []})
                    r["radius"].append(float(np.percentile(dist[(u > 0.2) & (u < 0.9)] if ((u > 0.2) & (u < 0.9)).sum() > 4 else dist, 75)))
                    r["end"].append(float((u.max() - 1) * L))
    return {k: {"radius": max(v["radius"]), "end": max(v["end"])} for k, v in res.items()}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spt", required=True)
    ap.add_argument("--bundle", required=True)
    ap.add_argument("--out", required=True)
    a = ap.parse_args()
    rest, parent = rigfk.load_rig(a.spt)
    paths = rigfk.crc_paths(rest, extra=[choreo.CIGARETTE, choreo.LIGHTER, choreo.FLAME, choreo.EMBER])
    env = UnityPy.load(a.bundle)
    tree = next(o.read_typetree() for o in env.objects if o.type.name == "AnimationClip" and o.read_typetree()["m_Name"] == "smoker_start")
    chans = cliplib.channels(tree, paths)
    values = cliplib.decode(tree)[1]
    pose = rigfk.Pose(rest, parent, chans, values[45:46].copy())
    preview.twist_relax(pose, 0, rest)
    mats = preview.bone_mats(pose, 0, rest, None)
    root = os.path.join(a.spt, HANDS)
    out = {}
    for folder in sorted(os.listdir(root)):
        d = os.path.join(root, folder)
        if not os.path.isdir(d):
            continue
        skins = [f for f in os.listdir(d) if f.endswith(".bundle") and "skin" in f]
        for f in skins:
            try:
                meshes = load_all_skins(os.path.join(d, f))
                m = measure(mats, pose, rest, meshes)
            except Exception as ex:
                print(f"{folder}/{f}: unreadable ({ex})")
                continue
            if len(m) < 20:
                print(f"{folder}/{f}: only {len(m)} finger segments measured, skipped")
                continue
            out[f"{folder}/{f}"] = m
            print(f"{folder}: thumb3 r {m.get('Lthumb3', {}).get('radius', 0) * 1000:.1f} mm, index3 r {m.get('Lindex3', {}).get('radius', 0) * 1000:.1f} mm")
    env_ = {}
    for seg in SEGS:
        vals = [v[seg] for v in out.values() if seg in v]
        if vals:
            env_[seg] = {"radius_max": max(x["radius"] for x in vals), "radius_min": min(x["radius"] for x in vals),
                         "end_max": max(x["end"] for x in vals), "end_min": min(x["end"] for x in vals)}
    json.dump({"variants": out, "envelope": env_}, open(a.out, "w"), indent=1)
    print("envelope", {k: (round(v["radius_min"] * 1000, 1), round(v["radius_max"] * 1000, 1)) for k, v in env_.items() if k.startswith("L")})


if __name__ == "__main__":
    main()
