using System;
using System.Collections.Generic;
using System.IO;
using EFT.InventoryLogic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The pack the hands take the cigarette from (PackShape): built per smoke on the left hand's IK marker from the
    /// actual pack in use. Its outer walls are the pack's own box with the pack item's own material (the game's prefab:
    /// GameModels.PreloadPacks) and the variant's artwork, tint and layout (PackArt, by property block, as on its item model);
    /// inside, plain card, the collar and its twenty cigarettes, dressed as this brand's. The clip's timeline places it
    /// (pgrip), shows it (Pack.vis) and opens the lid (PackLid.rx).</summary>
    internal sealed class PackModel
    {
        public const string Name = "SmokerPack";

        public Transform Root, Lid;
        private Transform _fillers, _spare;
        private float _lid = float.NaN;

        private static readonly Dictionary<string, (Mesh Body, Mesh Lid, PackShape.Box Box)> Meshes =
            new Dictionary<string, (Mesh, Mesh, PackShape.Box)>();
        private static Material _card;
        private static readonly HashSet<string> Warned = new HashSet<string>();

        /// <summary>The bundle name a pack item's model comes from (item_cigarettes_strike...): variants share their base's.</summary>
        public static string BundleOf(Item item)
        {
            var path = item?.Template?.Prefab.path;
            return string.IsNullOrEmpty(path) ? null : Path.GetFileNameWithoutExtension(path);
        }

        /// <summary>The pack for this smoke under `parent` (the left IK marker), or null when it can't be built (no geometry for
        /// that pack: the light-up then plays with the pack hidden). Reused on a pooled prefab.</summary>
        /// <param name="variant">the pack item's own variant (its art)</param>
        /// <param name="cigarettes">the variant the cigarettes are dressed as (null with a forced brand, as the hands' cigarette)</param>
        public static PackModel Dress(Transform parent, Item item, VariantInfo variant, Brand brand, VariantInfo cigarettes, int wear, bool golden, Material opaque)
        {
            if (parent == null || opaque == null)
            {
                return null;
            }

            var bundle = BundleOf(item);
            var faces = variant != null && string.Equals(variant.PackLayout, "faces", StringComparison.OrdinalIgnoreCase)
                        // (art that can't be read: the game's own box and layout, as its item model falls back)
                        && ArtFiles.Colour(variant.PackTexture, variant.PackGloss, ArtFiles.VanillaPackGloss) != null;
            var meshes = MeshesFor(bundle, faces);
            var old = parent.Find(Name);
            if (meshes == null)
            {
                if (old != null)
                {
                    old.gameObject.SetActive(false);
                }

                return null;
            }

            var model = new PackModel();
            var root = old;
            if (root == null)
            {
                root = new GameObject(Name).transform;
                root.SetParent(parent, false);
                root.gameObject.layer = parent.gameObject.layer;
            }

            model.Root = root;
            var body = Hierarchy.MeshChild(root, "Body");
            body.GetComponent<MeshFilter>().sharedMesh = meshes.Value.Body;
            var lidPivot = root.Find("LidPivot");
            if (lidPivot == null)
            {
                lidPivot = new GameObject("LidPivot").transform;
                lidPivot.SetParent(root, false);
                lidPivot.gameObject.layer = root.gameObject.layer;
            }

            var h = meshes.Value.Box.Hinge;
            lidPivot.localPosition = new Vector3(h.X, h.Y, h.Z);
            var lid = Hierarchy.MeshChild(lidPivot, "Lid");
            lid.GetComponent<MeshFilter>().sharedMesh = meshes.Value.Lid;
            model.Lid = lidPivot;

            var outer = MaterialFor(bundle);
            if (outer == null)
            {
                // not loaded yet: no pack this once rather than a white one
                if (old != null)
                {
                    old.gameObject.SetActive(false);
                }

                return null;
            }

            var card = GameFinish.Card(Card(opaque)) ?? Card(opaque);
            (model._outer, model._inner) = (outer, card);
            foreach (var part in new[] { body, lid })
            {
                var r = part.GetComponent<MeshRenderer>();
                r.sharedMaterials = new[] { outer, card };
                model._walls.Add(r);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                CigaretteLook.InWorldLight(r);
            }

            // the variant's art, tint and normal map on the outer walls only (its "faces" layout is already in the UVs)
            PackArt.ApplyTo(new[] { body.GetComponent<MeshRenderer>(), lid.GetComponent<MeshRenderer>() }, variant);
            model.Fill(meshes.Value.Box, brand, cigarettes, opaque, wear);
            ToolLook.ApplyGolden(model._spare, golden, opaque, wear);       // (put back by a cancel: the same cigarette)
            model.Test(body, lid, card);
            model.SetLid(0f);
            root.gameObject.SetActive(false);
            return model;
        }

        /// <summary>F12 Debug "Pack shading test": one suspect of the black spots taken away at a time.</summary>
        private void Test(Transform body, Transform lid, Material card)
        {
            var test = SmokerPlugin.PackShading != null ? SmokerPlugin.PackShading.Value : PackShadingTest.Normal;
            if (test == PackShadingTest.PlainWalls || test == PackShadingTest.WallsOnly)
            {
                _walls.Clear();         // the test says what is drawn
            }

            foreach (var part in new[] { body, lid })
            {
                var r = part.GetComponent<MeshRenderer>();
                r.lightProbeUsage = test == PackShadingTest.NoProbes ? UnityEngine.Rendering.LightProbeUsage.Off : UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                r.reflectionProbeUsage = test == PackShadingTest.NoProbes ? UnityEngine.Rendering.ReflectionProbeUsage.Off : UnityEngine.Rendering.ReflectionProbeUsage.BlendProbesAndSkybox;
                if (test == PackShadingTest.PlainWalls)
                {
                    r.SetPropertyBlock(null, 0);
                    r.sharedMaterials = new[] { card, card };
                }
                else if (test == PackShadingTest.FlatNormals)
                {
                    var block = new MaterialPropertyBlock();
                    r.GetPropertyBlock(block, 0);
                    block.SetTexture("_BumpMap", ToolLook.FlatNormal);
                    r.SetPropertyBlock(block, 0);
                }
                else if (test == PackShadingTest.WallsOnly)
                {
                    r.sharedMaterials = new[] { r.sharedMaterials[0] };
                }
            }

            if (_fillers != null)
            {
                _fillers.gameObject.SetActive(test != PackShadingTest.WallsOnly);
            }
        }

        /// <summary>Where the timeline puts it on the marker.</summary>
        public void Place(Vector3 position, Quaternion rotation) => Root.SetLocalPositionAndRotation(position, rotation);

        public void Show(bool shown)
        {
            if (Root != null && Root.gameObject.activeSelf != shown)
            {
                Root.gameObject.SetActive(shown);
                if (shown)
                {
                    ShowInside(LidAngle);
                }
            }
        }

        private readonly List<MeshRenderer> _walls = new List<MeshRenderer>();
        private Material _outer, _inner;
        private bool? _insideShown;

        /// <summary>The white card inside and the cigarettes are only drawn while the lid is open: shut, they lie half a
        /// millimetre behind the printed walls, and at 30 cm from the eye the two flickered through each other.</summary>
        private void ShowInside(float lid)
        {
            var open = lid > 0.5f;
            if (_insideShown == open)
            {
                return;         // (asked every frame the lid moves; reading sharedMaterials copies the list)
            }

            _insideShown = open;
            foreach (var r in _walls)
            {
                if (r != null && r.sharedMaterials.Length != (open ? 2 : 1))
                {
                    r.sharedMaterials = open ? new[] { _outer, _inner } : new[] { _outer };
                }
            }

            if (_fillers != null && _fillers.TryGetComponent<MeshRenderer>(out var cigarettes))
            {
                cigarettes.enabled = open;
            }
        }

        public bool Shown => Root != null && Root.gameObject.activeInHierarchy;

        public float LidAngle => float.IsNaN(_lid) ? 0f : _lid;

        public void SetLid(float degrees)
        {
            if (Lid == null || degrees == _lid)
            {
                return;
            }

            _lid = degrees;
            ShowInside(degrees);
            Lid.localRotation = Quaternion.AngleAxis(degrees, Vector3.right);
        }

        /// <summary>The cigarette that was going to be taken is back in its slot (a cancel before it left the pack): shown as one
        /// of the others, the hands' own cigarette hidden by the caller.</summary>
        public void PutBack(bool back)
        {
            if (_spare != null && _spare.gameObject.activeSelf != back)
            {
                _spare.gameObject.SetActive(back);
            }
        }

        /// <summary>The other nineteen (PackShape.Others: always a full pack), dressed as this brand's, unlit, merged into one mesh; and a spare in the draw slot for PutBack.</summary>
        private void Fill(PackShape.Box box, Brand brand, VariantInfo variant, Material opaque, int wear)
        {
            _fillers = Root.Find("Fillers");
            if (_fillers != null)
            {
                var oldMesh = _fillers.GetComponent<MeshFilter>()?.sharedMesh;
                if (oldMesh != null)
                {
                    UnityEngine.Object.Destroy(oldMesh);
                }

                _fillers.SetParent(null, false);
                UnityEngine.Object.Destroy(_fillers.gameObject);
            }

            _fillers = new GameObject("Fillers").transform;
            _fillers.SetParent(Root, false);
            _fillers.gameObject.layer = Root.gameObject.layer;
            if (PropKit.Cigarette == null)
            {
                return;
            }

            // the spare (the draw slot's own, for PutBack) is a whole cigarette; it is also the template of the other nineteen
            _spare = Filler(box, PackShape.DrawSlot, PackShape.DrawTopZ(box), brand, variant, opaque, wear);
            Merge(_spare, box, PackShape.TopZ(box));
            _spare.gameObject.SetActive(false);
        }

        /// <summary>The other nineteen as ONE mesh on Fillers (one submesh per material), moving with the pack: the dressed
        /// spare's parts copied to every other slot, instead of nineteen cigarette objects of five or six renderers each.</summary>
        private void Merge(Transform template, PackShape.Box box, float top)
        {
            var parts = new List<(Mesh Mesh, int Sub, Material Mat, Matrix4x4 Local)>();
            var toTemplate = template.worldToLocalMatrix;
            MeshRenderer like = null;
            foreach (var r in template.GetComponentsInChildren<MeshRenderer>(false))
            {
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null)
                {
                    continue;
                }

                like = like ?? r;
                var mats = r.sharedMaterials;
                for (var s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                {
                    if (mats[s] != null)
                    {
                        parts.Add((mesh, s, mats[s], toTemplate * r.transform.localToWorldMatrix));
                    }
                }
            }

            if (like == null)
            {
                return;
            }

            var groups = new List<(Material Mat, List<CombineInstance> Items)>();
            foreach (var slot in PackShape.Others())
            {
                var (x, y) = PackShape.Slot(box, slot);
                var at = Matrix4x4.Translate(new Vector3(x, y, top));     // standing, filter up, as Filler places one
                foreach (var p in parts)
                {
                    var g = groups.FindIndex(q => q.Mat == p.Mat);
                    if (g < 0)
                    {
                        groups.Add((p.Mat, new List<CombineInstance>()));
                        g = groups.Count - 1;
                    }

                    groups[g].Items.Add(new CombineInstance { mesh = p.Mesh, subMeshIndex = p.Sub, transform = at * p.Local });
                }
            }

            var perMaterial = new CombineInstance[groups.Count];
            for (var i = 0; i < groups.Count; i++)
            {
                var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.CombineMeshes(groups[i].Items.ToArray(), true, true);
                perMaterial[i] = new CombineInstance { mesh = m, transform = Matrix4x4.identity };
            }

            var all = new Mesh { name = "smoker_pack_fillers", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            all.CombineMeshes(perMaterial, false, false);
            all.RecalculateBounds();
            foreach (var c in perMaterial)
            {
                UnityEngine.Object.Destroy(c.mesh);
            }

            _fillers.gameObject.AddComponent<MeshFilter>().sharedMesh = all;
            _fillers.gameObject.AddComponent<OwnedMeshes>().Meshes.Add(all);      // it goes with the pack
            var mr = _fillers.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterials = groups.ConvertAll(g => g.Mat).ToArray();
            mr.shadowCastingMode = like.shadowCastingMode;
            mr.receiveShadows = like.receiveShadows;
            mr.lightProbeUsage = like.lightProbeUsage;
            mr.reflectionProbeUsage = like.reflectionProbeUsage;
        }

        private Transform Filler(PackShape.Box box, int slot, float top, Brand brand, VariantInfo variant, Material opaque, int wear)
        {
            var c = UnityEngine.Object.Instantiate(PropKit.Cigarette, _fillers, false).transform;
            c.name = "Filler";
            Hierarchy.SetLayer(c, _fillers.gameObject.layer);
            var (x, y) = PackShape.Slot(box, slot);
            // the cigarette's parts run along its +z from the filter end: standing in the pack, filter up (the lid's -z)
            c.localPosition = new Vector3(x, y, top);
            c.localRotation = Quaternion.identity;
            foreach (var part in new[] { "Scorch", "Ash", "Ember", PropLayout.SmokePoint })
            {
                var p = c.Find(part);
                if (p != null)
                {
                    p.gameObject.SetActive(false);
                }
            }

            ToolLook.ApplyBrand(c, brand, variant, opaque, wear);
            c.gameObject.SetActive(true);
            return c;
        }

        /// <summary>The body and lid meshes of a pack: its box from the part file (the game's UVs), or for a "faces" variant the
        /// faces layout's box of the same size. Null when the part file has no such pack.</summary>
        private static (Mesh Body, Mesh Lid, PackShape.Box Box)? MeshesFor(string bundle, bool faces)
        {
            if (string.IsNullOrEmpty(bundle))
            {
                return null;
            }

            var key = bundle + (faces ? "|faces" : "");
            if (Meshes.TryGetValue(key, out var cached) && cached.Body != null && cached.Lid != null)
            {
                return cached;
            }

            var part = GameParts.Get("pack/" + bundle, "Box");
            if (part == null)
            {
                if (Warned.Add(bundle))
                {
                    SmokerPlugin.Log.LogWarning($"Smoker: no box for the {bundle} pack in the part file (tools/art/gameart.py): " +
                                                "the pack isn't drawn in the hands");
                }

                return null;
            }

            var xyz = new List<float>();
            var nrm = new List<float>();
            var uv = new List<float>();
            for (var i = 0; i < part.Vertices.Length; i++)
            {
                var v = part.Vertices[i] + part.Pivot;
                xyz.AddRange(new[] { v.x, v.y, v.z });
                nrm.AddRange(new[] { part.Normals[i].x, part.Normals[i].y, part.Normals[i].z });
                uv.AddRange(new[] { part.Uvs[i].x, part.Uvs[i].y });
            }

            var source = PackShape.FromVertices(xyz, nrm, uv);
            if (source == null)
            {
                if (Warned.Add(bundle))
                {
                    SmokerPlugin.Log.LogWarning($"Smoker: the {bundle} pack's model isn't a plain box: the pack isn't drawn in the hands");
                }

                return null;
            }

            var (box, sides) = source.Value;
            if (faces)
            {
                var m = PackLayout.Box(box.X0, box.X1, box.Y0, box.Y1, box.Z0, box.Z1);
                var laid = PackShape.FromVertices(m.Vertices, m.Normals, m.Uvs);
                if (laid != null)
                {
                    sides = laid.Value.Faces;
                }
            }

            var made = (CigaretteLook.ToMesh(PackShape.Body(box, sides), "pack_body_" + key),
                        CigaretteLook.ToMesh(PackShape.Lid(box, sides), "pack_lid_" + key), box);
            Meshes[key] = made;
            return made;
        }

        /// <summary>The pack item's own material (loaded with its bundle at the raid start), or null until it has.</summary>
        private static Material MaterialFor(string bundle)
        {
            if (GameModels.PackMaterials.TryGetValue(bundle, out var m) && m != null)
            {
                return m;
            }

            GameModels.PreloadPacks();
            if (Warned.Add("material " + bundle))
            {
                SmokerPlugin.Log.LogWarning($"Smoker: the {bundle} pack's material isn't loaded yet: no pack in the hands this time");
            }

            return null;
        }

        /// <summary>A plain white map (the game's shader reads its gloss from the colour map's alpha, so it needs one).</summary>
        private static CigaretteArt.Image White()
        {
            var img = new CigaretteArt.Image(4, 4);
            for (var i = 0; i < 16; i++)
            {
                img.Set(i % 4, i / 4, 1f, 1f, 1f);
            }

            return img;
        }

        private static Material Card(Material opaque)
        {
            if (_card == null)
            {
                _card = CigaretteLook.Clone(opaque, "pack_card", CigaretteLook.Tex("card_white", White), new Color(0.86f, 0.84f, 0.79f), 0.08f);
            }

            return _card;
        }
    }
}
