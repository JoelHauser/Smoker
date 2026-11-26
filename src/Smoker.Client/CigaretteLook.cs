using System;
using System.Collections.Generic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Builds the first-person cigarette and lighter from CigaretteArt: clean meshes (the shipped ones had
    /// scrambled UVs and mixed winding) and procedural textures on materials cloned from the bundle's own (so the shaders
    /// and their compiled variants are ones the bundle ships: Standard with and without _EMISSION, and the legacy
    /// particle shader). Same part names, sizes and local layout as the bundle prefab, so the grip, the burn-down and
    /// the thrown copy keep working; the open paper end gets cut tobacco, the tip smoke moves to CigaretteSmoke.</summary>
    internal static class CigaretteLook
    {
        public const float AshMeshLength = 0.0028f;
        private static Material _smoke, _flame, _spark;
        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();

        internal static Texture2D Tex(string name, Func<CigaretteArt.Image> make, bool wrapV = false)
        {
            if (Textures.TryGetValue(name, out var t) && t != null)
            {
                return t;
            }

            var img = make();
            t = new Texture2D(img.Width, img.Height, TextureFormat.RGBA32, true, false)
            {
                name = "smoker_" + name,
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = wrapV ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            };
            // level 0 only (LoadRawTextureData wants the whole mip chain for a mipmapped texture and threw); Apply
            // builds the smaller levels
            t.SetPixelData(img.Rgba, 0);
            t.Apply(true, true);
            UnityEngine.Object.DontDestroyOnLoad(t);
            Textures[name] = t;
            return t;
        }

        internal static Mesh ToMesh(CigaretteArt.Mesh m, string name)
        {
            var mesh = new Mesh { name = "smoker_" + name };
            var v = new List<Vector3>(m.Count);
            var n = new List<Vector3>(m.Count);
            var uv = new List<Vector2>(m.Count);
            for (var i = 0; i < m.Count; i++)
            {
                v.Add(new Vector3(m.Vertices[i * 3], m.Vertices[i * 3 + 1], m.Vertices[i * 3 + 2]));
                n.Add(new Vector3(m.Normals[i * 3], m.Normals[i * 3 + 1], m.Normals[i * 3 + 2]));
                uv.Add(new Vector2(m.Uvs[i * 2], m.Uvs[i * 2 + 1]));
            }

            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = m.Submeshes.Count;
            for (var s = 0; s < m.Submeshes.Count; s++)
            {
                mesh.SetTriangles(m.Submeshes[s], s, true);
            }

            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            UnityEngine.Object.DontDestroyOnLoad(mesh);
            return mesh;
        }

        internal static Material Clone(Material from, string name, Texture2D main, Color color, float gloss, float metallic = 0f,
                                      Texture2D emission = null, Color? emissionColor = null)
        {
            var m = new Material(from) { name = "smoker_" + name };
            if (m.HasProperty("_MainTex"))
            {
                m.SetTexture("_MainTex", main);
            }

            if (m.HasProperty("_Color"))
            {
                m.SetColor("_Color", color);
            }

            if (m.HasProperty("_Glossiness"))
            {
                m.SetFloat("_Glossiness", gloss);
            }

            if (m.HasProperty("_Metallic"))
            {
                m.SetFloat("_Metallic", metallic);
            }

            if (emission != null && m.HasProperty("_EmissionMap"))
            {
                m.SetTexture("_EmissionMap", emission);
                m.SetColor("_EmissionColor", emissionColor ?? Color.black);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            UnityEngine.Object.DontDestroyOnLoad(m);
            return m;
        }

        private static void SetPart(Transform root, string part, Mesh mesh, Material material)
        {
            var t = root.Find(part);
            if (t == null)
            {
                return;
            }

            var filter = t.GetComponent<MeshFilter>();
            var renderer = t.GetComponent<MeshRenderer>();
            if (filter != null)
            {
                filter.sharedMesh = mesh;
            }

            if (renderer != null && material != null)
            {
                renderer.sharedMaterial = material;
            }
        }

        /// <summary>A cigarette part lit like the hands holding it: the scene's light probes, its reflection probes (or
        /// the sky's) and shadows falling on it, set explicitly so no prefab setting leaves a part lit on its own.</summary>
        internal static void InWorldLight(Renderer r)
        {
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbesAndSkybox;
            r.receiveShadows = true;
        }

        private static Material MaterialOf(Transform root, string part) =>
            root.Find(part)?.GetComponent<Renderer>()?.sharedMaterial;

        /// <summary>A dressed, inactive copy of the bundle's cigarette, kept for the rest of the session: the held
        /// cigarette is made from it and CigaretteBurn takes its baseline sizes from it. Null if dressing failed
        /// (the caller keeps the bundle prefab).</summary>
        public static GameObject BuildCigarette(GameObject bundlePrefab)
        {
            GameObject copy = null;
            try
            {
                copy = UnityEngine.Object.Instantiate(bundlePrefab);
                copy.name = bundlePrefab.name;
                copy.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(copy);
                var root = copy.transform;
                var opaque = MaterialOf(root, "Paper");
                var glowing = MaterialOf(root, "Ember");
                if (opaque == null || glowing == null)
                {
                    throw new InvalidOperationException("the bundle cigarette has no Paper/Ember materials");
                }

                SetPart(root, "Paper", ToMesh(CigaretteArt.Cylinder(0.0039f, 0.049f), "paper"),
                    Clone(opaque, "paper", Tex("paper", CigaretteArt.Paper), Color.white, 0.14f));
                SetPart(root, "Filter", ToMesh(CigaretteArt.Cylinder(0.0039f, 0.023f), "filter"),
                    Clone(opaque, "filter", Tex("filter", CigaretteArt.Filter), Color.white, 0.18f));
                SetPart(root, "FilterStain", ToMesh(CigaretteArt.Cylinder(0.0039f, 0.004f, true, false, new[] { 0.75f, 0f, 0.25f, 1f }, 0.75f), "filter_end"),
                    Clone(opaque, "filter_end", Tex("filter_end", CigaretteArt.FilterEnd), Color.white, 0.16f));
                SetPart(root, "Band", ToMesh(CigaretteArt.Cylinder(0.00392f, 0.0012f), "band"), null);
                SetPart(root, "Scorch", ToMesh(CigaretteArt.Cylinder(0.003905f, 0.0025f), "scorch"),
                    Clone(opaque, "scorch", Tex("scorch", CigaretteArt.Scorch), Color.white, 0.06f));
                SetPart(root, "Ash", ToMesh(CigaretteArt.AshColumn(), "ash"),
                    Clone(glowing, "ash", Tex("ash", CigaretteArt.Ash), Color.white, 0.03f, 0f, Tex("ash_glow", CigaretteArt.AshGlow),
                        new Color(0.05f, 0.05f, 0.05f)));
                SetPart(root, "Ember", ToMesh(CigaretteArt.EmberRing(), "ember"),
                    Clone(glowing, "ember", Tex("ember", CigaretteArt.Ember), Color.white, 0.05f, 0f, Tex("ember_glow", CigaretteArt.EmberGlow),
                        new Color(0.8f, 0.8f, 0.8f)));

                var tobacco = new GameObject("Tobacco");
                tobacco.layer = copy.layer;
                tobacco.transform.SetParent(root, false);
                tobacco.transform.localPosition = new Vector3(0f, 0f, CigaretteBurn.PaperEnd);
                tobacco.AddComponent<MeshFilter>().sharedMesh = ToMesh(CigaretteArt.Disc(0.00385f), "tobacco");
                var tr = tobacco.AddComponent<MeshRenderer>();
                tr.sharedMaterial = Clone(opaque, "tobacco", Tex("tobacco", CigaretteArt.Tobacco), Color.white, 0.02f);
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // the tip smoke is CigaretteSmoke now (world space, emitted where the tip is rendered)
                var tip = root.Find("Ember/TipSmoke");
                if (tip != null)
                {
                    UnityEngine.Object.DestroyImmediate(tip.gameObject);
                }

                foreach (var r in copy.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    InWorldLight(r);
                }

                return copy;
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: could not build the detailed cigarette, keeping the bundle's: {ex.Message}");
                if (copy != null)
                {
                    UnityEngine.Object.Destroy(copy);
                }

                return null;
            }
        }

        private static Mesh _lighterBody, _lighterWheel;
        private static Material[] _lighterMaterials;
        private static Material _wheelMaterial;

        /// <summary>The held lighter's model: plastic body, chrome hood with vents and nozzle, the wheel fork, the gas
        /// lever, and a knurled wheel ("Wheel", turned by FlameFx on each strike). In the Crickent model's frame and
        /// scale (the caller scales "Model" by the hand scale). False if it couldn't be built.</summary>
        public static bool DressLighter(Transform model, Material opaque)
        {
            try
            {
                if (_lighterBody == null || _lighterWheel == null || _lighterMaterials == null || _wheelMaterial == null)
                {
                    // built into locals and kept only when all of it worked (a failure part-way left the cache half
                    // filled, and the next lighter then failed on a null material list)
                    var body = ToMesh(CigaretteArt.LighterBody(), "lighter");
                    var wheelMesh = ToMesh(CigaretteArt.LighterWheel(), "lighter_wheel");
                    var materials = new[]
                    {
                        Clone(opaque, "lighter_body", Tex("plastic", CigaretteArt.Plastic, true), new Color(0.62f, 0.07f, 0.05f), 0.72f),
                        Clone(opaque, "lighter_hood", Tex("hood", CigaretteArt.Hood, true), new Color(0.92f, 0.92f, 0.94f), 0.78f, 1f),
                        Clone(opaque, "lighter_lever", Tex("plastic", CigaretteArt.Plastic, true), new Color(0.11f, 0.11f, 0.12f), 0.45f),
                    };
                    var wheelMaterial = Clone(opaque, "lighter_wheel", Tex("wheel", CigaretteArt.Wheel, true), new Color(0.8f, 0.8f, 0.82f), 0.5f, 0.9f);
                    (_lighterBody, _lighterWheel, _lighterMaterials, _wheelMaterial) = (body, wheelMesh, materials, wheelMaterial);
                }

                model.GetComponent<MeshFilter>().sharedMesh = _lighterBody;
                model.GetComponent<MeshRenderer>().sharedMaterials = _lighterMaterials;
                var wheel = model.Find("Wheel");
                if (wheel == null)
                {
                    wheel = new GameObject("Wheel").transform;
                    wheel.SetParent(model, false);
                    wheel.gameObject.layer = model.gameObject.layer;
                    wheel.gameObject.AddComponent<MeshFilter>();
                    wheel.gameObject.AddComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }

                wheel.localPosition = new Vector3(CigaretteArt.WheelCentre[0], CigaretteArt.WheelCentre[1], CigaretteArt.WheelCentre[2]);
                wheel.GetComponent<MeshFilter>().sharedMesh = _lighterWheel;
                wheel.GetComponent<MeshRenderer>().sharedMaterial = _wheelMaterial;
                return true;
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: could not build the detailed lighter, using the Crickent model: {ex.Message}");
                return false;
            }
        }

        private static Shader Find(string name, Shader fallback)
        {
            var s = Shader.Find(name);
            return s != null && s.isSupported ? s : fallback;
        }

        /// <summary>Thin wispy smoke (legacy alpha-blended particles, the bundle's smoke shader).</summary>
        public static Material SmokeMaterial(Material template)
        {
            if (_smoke == null && template != null)
            {
                _smoke = new Material(template) { name = "smoker_tip_smoke", mainTexture = Tex("smoke", CigaretteArt.Smoke) };
                if (_smoke.HasProperty("_TintColor"))
                {
                    _smoke.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
                }

                UnityEngine.Object.DontDestroyOnLoad(_smoke);
            }

            return _smoke;
        }

        private static Material _ribbon, _puff;
        private static readonly Mesh[] AshMeshes = new Mesh[CigaretteArt.AshVariants];

        /// <summary>One of the ash shapes (built on first use, kept for the session).</summary>
        public static Mesh AshMesh(int variant)
        {
            var v = ((variant % AshMeshes.Length) + AshMeshes.Length) % AshMeshes.Length;
            if (AshMeshes[v] == null)
            {
                AshMeshes[v] = ToMesh(CigaretteArt.AshColumn(v), "ash" + v);
            }

            return AshMeshes[v];
        }

        /// <summary>The tip smoke's thread (particle ribbons), same shader as the smoke.</summary>
        public static Material RibbonMaterial(Material template)
        {
            if (_ribbon == null && template != null)
            {
                _ribbon = new Material(template) { name = "smoker_smoke_ribbon", mainTexture = Tex("smoke_ribbon", CigaretteArt.SmokeRibbon) };
                if (_ribbon.HasProperty("_TintColor"))
                {
                    _ribbon.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
                }

                UnityEngine.Object.DontDestroyOnLoad(_ribbon);
            }

            return _ribbon;
        }

        private static Material _wisp;

        /// <summary>The tip smoke's breakup wisps: the exhale's lumpy puff texture, a lighter tint (they are many and
        /// stretched), same shader as the smoke.</summary>
        public static Material WispMaterial(Material template)
        {
            if (_wisp == null && template != null)
            {
                _wisp = new Material(template) { name = "smoker_smoke_wisp", mainTexture = Tex("puff", CigaretteArt.Puff) };
                if (_wisp.HasProperty("_TintColor"))
                {
                    _wisp.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.4f));
                }

                UnityEngine.Object.DontDestroyOnLoad(_wisp);
            }

            return _wisp;
        }

        /// <summary>The exhaled cloud's puffs, same shader as the smoke.</summary>
        public static Material PuffMaterial(Material template)
        {
            if (_puff == null && template != null)
            {
                var sheet = Tex("puff_sheet", CigaretteArt.PuffSheet);
                sheet.wrapModeU = TextureWrapMode.Clamp;         // a sheet of tiles: never wrap into the next one
                _puff = new Material(template) { name = "smoker_exhale_puff", mainTexture = sheet };
                if (_puff.HasProperty("_TintColor"))
                {
                    _puff.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
                }

                UnityEngine.Object.DontDestroyOnLoad(_puff);
            }

            return _puff;
        }

        /// <summary>Flame and spark cards: additive particles when the game has the shader, else alpha-blended.</summary>
        public static Material FlameMaterial(Material template)
        {
            if (_flame == null && template != null)
            {
                var additive = Find("Legacy Shaders/Particles/Additive", null);
                _flame = new Material(template) { name = "smoker_flame", mainTexture = Tex("flame", CigaretteArt.Flame) };
                if (additive != null)
                {
                    _flame.shader = additive;
                }

                if (_flame.HasProperty("_TintColor"))
                {
                    // neutral: the additive shader doubles colour and tint, so 0.5 leaves FlameFx's vertex colours as they are
                    _flame.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
                }

                _flame.renderQueue = 3100;
                UnityEngine.Object.DontDestroyOnLoad(_flame);
                SmokerPlugin.Log.LogInfo($"Smoker: flame drawn with {_flame.shader.name}");
            }

            return _flame;
        }

        public static Material SparkMaterial(Material template)
        {
            if (_spark == null && template != null)
            {
                _spark = new Material(FlameMaterial(template)) { name = "smoker_spark", mainTexture = Tex("spark", CigaretteArt.Spark) };
                if (_spark.HasProperty("_TintColor"))
                {
                    _spark.SetColor("_TintColor", new Color(1f, 0.85f, 0.6f, 0.5f));
                }

                UnityEngine.Object.DontDestroyOnLoad(_spark);
            }

            return _spark;
        }

        public static Mesh FlameCard() => ToMesh(CigaretteArt.FlameCard(0.0095f, 0.02f), "flame_card");
    }
}
