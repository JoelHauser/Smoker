"""The game's first-person hands meshes, any of them (one per top), for fits and checks that must hold for every top.

handsurvey.py measured all of them: skin 10-15 mm off the bone line at the fingertips, up to ~20 mm at the base
segments, varying by up to ~4.5 mm between tops at the same joint. A contact fitted to one glove clips another, so the
tool clips are fitted against FIT (the thickest at the joints that touch a tool: none of them may go into a part) and
checked against THIN (the thinnest: the gap it leaves where the thick ones touch).
"""
import os

import numpy as np
import UnityPy

import choreo
import preview

HANDS = "EscapeFromTarkov_Data/StreamingAssets/Windows/assets/content/hands"
# from handsurvey.py (2026-11-24, 76 meshes): the thickest at the joints a tool or the other hand touches, the thinnest
FIT = ["hands_bear_polevoi/hands_bear_polevoi.skin.bundle", "hands_bear_hawaii_02/hands_bear_hawaii_02.skin.bundle",
       "hands_bear_zaslon/hands_bear_zaslon.skin.bundle", "hands_usec_hawaii_02/hands_usec_hawaii_02.skin.bundle",
       "hands_arena_intermediate/hands_arena_intermediate_usec.skin.bundle", "hands_bear_voin/hands_bear_voin.skin.bundle"]
THIN = ["hands_wild_rainparka/hands_wild_rainparka.skin.bundle"]
DEFAULT = "hands_bear_tactical_long/hands_bear_tactical_long.skin.bundle"


def label_of(n):
    for side in "LR":
        if f"Human{side}Digit" in n:
            return f"{side}{choreo.FINGERS[int(n[-2])]}{n[-1]}"
        if f"Human{side}Palm" in n:
            return f"{side}palm"
    return "arm"


class HandMesh:
    """Every skinned mesh of one hands bundle, merged: verts, tris, skin weights, labels (finger segment / palm / arm)."""

    def __init__(self, spt, rel):
        from UnityPy.helpers.MeshHelper import MeshHandler
        self.name = rel.split("/")[0]
        env = UnityPy.load(os.path.join(spt, HANDS, rel))
        objs = {o.path_id: o for o in env.objects}
        # the bones come from the hands' _bonePaths component (EFT binds them at runtime), one list per skinned mesh
        bone_lists = []
        for o in env.objects:
            if o.type.name == "MonoBehaviour":
                try:
                    t = o.read_typetree()
                except Exception:
                    continue
                if "_bonePaths" in t:
                    bone_lists.append([p.split("/")[-1] for p in t["_bonePaths"]])
        V, T, W, B, BIND, NAMES = [], [], [], [], [], []
        for o in env.objects:
            if o.type.name != "SkinnedMeshRenderer":
                continue
            smr = o.read_typetree()
            mo = objs.get(smr["m_Mesh"]["m_PathID"])
            if mo is None:
                continue
            h = MeshHandler(mo.read())
            h.process()
            if not h.m_BoneWeights:
                continue
            tree = mo.read_typetree()
            v = np.array(h.m_Vertices, float).reshape(-1, 3)
            idx = np.array(h.m_IndexBuffer, int)
            tris = []
            for sm in tree["m_SubMeshes"]:
                first = sm["firstByte"] // (2 if h.m_Use16BitIndices else 4)
                tris.append(idx[first:first + sm["indexCount"]].reshape(-1, 3))
            nb = len(tree["m_BindPose"])
            names = next((b for b in bone_lists if len(b) == nb), None)
            if names is None:
                names = []
                for bp in smr["m_Bones"]:
                    tf = objs.get(bp["m_PathID"])
                    go = objs.get(tf.read_typetree()["m_GameObject"]["m_PathID"]) if tf is not None else None
                    names.append(go.read_typetree()["m_Name"] if go is not None else "?")
            base = sum(len(x) for x in V)
            bone_base = len(NAMES)
            V.append(v)
            T.append(np.vstack(tris) + base)
            W.append(np.array(h.m_BoneWeights, float).reshape(len(v), -1))
            B.append(np.array(h.m_BoneIndices, int).reshape(len(v), -1) + bone_base)
            BIND.append(np.array([[[m[f"e{r}{c}"] for c in range(4)] for r in range(4)] for m in tree["m_BindPose"]]))
            NAMES += names
        k = max(w.shape[1] for w in W)
        pad = lambda a, fill: np.hstack([a, np.full((len(a), k - a.shape[1]), fill)]) if a.shape[1] < k else a
        self.mesh = preview.MeshData(np.vstack(V), np.vstack(T), None, weights=np.vstack([pad(w, 0.0) for w in W]),
                                     bones=np.vstack([pad(b, 0) for b in B]), bind=np.vstack(BIND), bone_names=NAMES)
        dom = self.mesh.bones[np.arange(len(self.mesh.verts)), np.argmax(self.mesh.weights, axis=1)]
        self.labels = np.array([label_of(NAMES[i]) for i in dom])
        self.tris = self.mesh.tris

    def skin(self, mats):
        return preview.skin(self.mesh, mats)


def load(spt, rels):
    return [HandMesh(spt, r) for r in rels]
