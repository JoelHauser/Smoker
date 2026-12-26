using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The cigarette and the held lighter from CigaretteArt: meshes and procedural textures on materials cloned
    /// from the bundle's carriers (PropKit), so the shaders and their compiled variants are ones the bundle ships:
    /// Standard with and without _EMISSION, and the legacy particle shader. Parts laid out by PropLayout.</summary>
    internal static class CigaretteLook
    {
        /// <summary>The ordinary paper (BuildCigarette's).</summary>
        public static Material PaperMaterial { get; private set; }
        public static Material TobaccoMaterial { get; private set; }

        /// <summary>The ash's and the coal's own Standard materials (emission maps), for GameFinish and TipGlow.</summary>
        public static Material AshMaterial { get; private set; }
        public static Material EmberMaterial { get; private set; }
        private static Material _smoke, _flame, _flameRoot, _spark;
        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();

        internal static Texture2D Tex(string name, Func<CigaretteArt.Image> make, bool wrapV = false, bool linear = false)
        {
            if (Textures.TryGetValue(name, out var t) && t != null)
            {
                return t;
            }

            var img = Prepared.Take("tex_" + name, make);
            t = (new Texture2D(img.Width, img.Height, TextureFormat.RGBA32, true, linear)
            {
                name = "smoker_" + name,
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = wrapV ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
            }).KeepLoaded();
            // level 0 only (LoadRawTextureData wants the whole mip chain for a mipmapped texture and threw); Apply
            // builds the smaller levels
            // SPT 5: SetPixelData has no native function in this game build (SetPixelDataImplSpan_Injected); SetPixels32 does
            var px = new Color32[img.Width * img.Height];
            for (int i = 0, b = 0; i < px.Length; i++, b += 4)
            {
                px[i] = new Color32 { r = img.Rgba[b], g = img.Rgba[b + 1], b = img.Rgba[b + 2], a = img.Rgba[b + 3] };
            }

            t.SetPixels32(px, 0);
            t.Apply(true, true);
            UnityEngine.Object.DontDestroyOnLoad(t);
            Textures[name] = t;
            return t;
        }

        private static void Ahead(string name, Func<CigaretteArt.Image> make)
        {
            if (!Textures.TryGetValue(name, out var t) || t == null)
            {
                Prepared.Add("tex_" + name, () => make());
            }
        }

        /// <summary>The pixels of what every smoke needs, drawn on another thread (Prepared): the names and makers are Tex's callers'.
        /// Without it they are drawn on the frame that asks, some 300 ms in all.</summary>
        internal static void DrawAhead()
        {
            Ahead("paper", CigaretteArt.Paper);
            Ahead("filter", CigaretteArt.Filter);
            Ahead("filter_end", CigaretteArt.FilterEnd);
            Ahead("scorch", CigaretteArt.Scorch);
            Ahead("ash", CigaretteArt.Ash);
            Ahead("ash_glow", CigaretteArt.AshGlow);
            Ahead("ember", CigaretteArt.Ember);
            Ahead("ember_glow", CigaretteArt.EmberGlow);
            Ahead("tobacco", CigaretteArt.Tobacco);
            Ahead("smoke", CigaretteArt.Smoke);
            Ahead("puff_sheet", CigaretteArt.PuffSheet);
            Ahead("flame", CigaretteArt.Flame);
            Ahead("spark", CigaretteArt.Spark);
            Ahead("plastic", CigaretteArt.Plastic);
            if (!_gasFailed)
            {
                CigarLook.UnpackLighterAhead();
                if (_gasCase == null || _gasWheel == null)
                {
                    Prepared.Add("mesh_lighter", LighterArt.Case);
                    Prepared.Add("mesh_lighter_wheel", LighterArt.Wheel);
                }
            }
        }

        /// <summary>The same for one brand's cigarettes and every wear of them (ToolLook.ApplyBrand, GameFinish).</summary>
        internal static void DrawAhead(Brand brand)
        {
            var key = brand.ToString().ToLowerInvariant();
            Ahead("filter_" + key, () => CigaretteArt.FilterFor(brand));
            Ahead("filter_end_" + key, () => CigaretteArt.FilterEndFor(brand));
            if (brand != Brand.Generic)
            {
                Ahead("paper_" + key, () => CigaretteArt.PaperFor(brand));
                if (brand != Brand.Malboro)
                {
                    Ahead("tobacco_" + key, () => CigaretteArt.TobaccoFor(brand));
                }
            }

            for (var i = 0; i < CigaretteArt.WearVariants; i++)
            {
                var wear = i;
                Ahead($"wear_paper_{wear}", () => CigaretteArt.WearNormal(wear, false));
                Ahead($"wear_filter_{wear}", () => CigaretteArt.WearNormal(wear, true));
            }
        }

        /// <summary>The golden cigarette's, in the game's gold (ToolLook.GameGold): 200 ms of them.</summary>
        internal static void DrawGoldAhead()
        {
            Ahead("paper_gold_game", () => CigaretteArt.GoldPaper(true));
            Ahead("paper_gold_normal", CigaretteArt.GoldPaperNormal);
            Ahead("filter_gold_game", () => CigaretteArt.GoldFilter(true));
            Ahead("filter_end_gold_game", () => CigaretteArt.GoldFilterEnd(true));
        }

        internal static Mesh ToMesh(CigaretteArt.Mesh m, string name)
        {
            var mesh = new Mesh { name = "smoker_" + name };
            var v = new List<Vector3>(m.Count);
            var n = new List<Vector3>(m.Count);
            var uv = new List<Vector2>(m.Count);
            for (var i = 0; i < m.Count; i++)
            {
                v.Add(new Vector3 { x = m.Vertices[i * 3], y = m.Vertices[i * 3 + 1], z = m.Vertices[i * 3 + 2] });
                n.Add(new Vector3 { x = m.Normals[i * 3], y = m.Normals[i * 3 + 1], z = m.Normals[i * 3 + 2] });
                uv.Add(new Vector2 { x = m.Uvs[i * 2], y = m.Uvs[i * 2 + 1] });
            }

            mesh.vertices = v.ToArray();
            mesh.normals = n.ToArray();
            mesh.uv = uv.ToArray();
            mesh.colors32 = Enumerable.Repeat(new Color32 { r = 255, g = 255, b = 255, a = 255 }, v.Count).ToArray();      // TipGlow's additive shader multiplies by them
            mesh.subMeshCount = m.Submeshes.Count;
            for (var s = 0; s < m.Submeshes.Count; s++)
            {
                mesh.SetTriangles(m.Submeshes[s].ToArray(), s, true);
            }

            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            UnityEngine.Object.DontDestroyOnLoad(mesh);
            return mesh;
        }

        internal static Material Clone(Material from, string name, Texture2D main, Color color, float gloss, float metallic = 0f,
                                      Texture2D emission = null, Color? emissionColor = null)
        {
            var m = (new Material(from) { name = "smoker_" + name }).KeepLoaded();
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
                m.SetColor("_EmissionColor", emissionColor ?? UMath.ColorBlack);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            UnityEngine.Object.DontDestroyOnLoad(m);
            return m;
        }

        /// <summary>One part of the cigarette at its place on the axis (PropLayout), drawn with this mesh and material,
        /// lit like the hands holding it and casting no shadow.</summary>
        private static Transform AddPart(Transform root, string part, Mesh mesh, Material material)
        {
            var spec = PropLayout.CigaretteParts.First(p => p.Name == part);
            var t = new GameObject(part).transform;
            t.SetParent(root, false);
            t.localPosition = new Vector3 { x = 0f, y = 0f, z = spec.Centre };
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            InWorldLight(r);
            return t;
        }

        /// <summary>A cigarette part lit like the hands holding it: the scene's light probes, its reflection probes (or
        /// the sky's) and shadows falling on it, set explicitly so no prefab setting leaves a part lit on its own.</summary>
        internal static void InWorldLight(Renderer r)
        {
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbesAndSkybox;
            r.receiveShadows = true;
        }

        /// <summary>The cigarette template (inactive, kept for the session): the held cigarette is copied from it and
        /// CigaretteBurn takes its baseline sizes from it. Parts named and placed by PropLayout (the clips and the burn
        /// find them by name); the open paper end gets cut tobacco. The tip smoke is CigaretteSmoke (world space).</summary>
        public static GameObject BuildCigarette(Material opaque, Material glowing)
        {
            var copy = PropKit.Template(PropLayout.Cigarette);
            try
            {
                var root = copy.transform;
                root.localRotation = PropLayout.CigaretteRotation;
                var r = PropLayout.Radius;
                PaperMaterial = Clone(opaque, "paper", Tex("paper", CigaretteArt.Paper), UMath.ColorWhite, 0.14f);
                AddPart(root, "Paper", ToMesh(CigaretteArt.PrintedCylinder(r, PropLayout.PaperLength), "paper"), PaperMaterial);
                AddPart(root, "Filter", ToMesh(CigaretteArt.PrintedCylinder(r, Length("Filter")), "filter"),
                    Clone(opaque, "filter", Tex("filter", CigaretteArt.Filter), UMath.ColorWhite, 0.18f));
                AddPart(root, "FilterStain", ToMesh(CigaretteArt.Cylinder(r, Length("FilterStain"), true, false, new[] { 0.75f, 0f, 0.25f, 1f }, 0.75f), "filter_end"),
                    Clone(opaque, "filter_end", Tex("filter_end", CigaretteArt.FilterEnd), UMath.ColorWhite, 0.16f));
                // the band takes its colour per brand (ToolLook.ApplyBrand); plain paper until then
                AddPart(root, "Band", ToMesh(CigaretteArt.PrintedCylinder(r + 0.00002f, Length("Band")), "band"), PaperMaterial);
                AddPart(root, "Scorch", ToMesh(CigaretteArt.Cylinder(r + 0.000005f, Length("Scorch")), "scorch"),
                    GameFinish.StandardScorch = Clone(opaque, "scorch", Tex("scorch", CigaretteArt.Scorch), UMath.ColorWhite, 0.06f));
                AddPart(root, "Ash", ToMesh(CigaretteArt.AshColumn(), "ash"),
                    AshMaterial = Clone(glowing, "ash", Tex("ash", CigaretteArt.Ash), UMath.ColorWhite, 0.03f, 0f, Tex("ash_glow", CigaretteArt.AshGlow),
                        new Color { r = 0.05f, g = 0.05f, b = 0.05f, a = 1f }));
                AddPart(root, "Ember", ToMesh(CigaretteArt.EmberRing(), "ember"),
                    EmberMaterial = Clone(glowing, "ember", Tex("ember", CigaretteArt.Ember), UMath.ColorWhite, 0.05f, 0f, Tex("ember_glow", CigaretteArt.EmberGlow),
                        new Color { r = 0.8f, g = 0.8f, b = 0.8f, a = 1f }));

                var smoke = new GameObject(PropLayout.SmokePoint).transform;
                smoke.SetParent(root, false);
                smoke.localPosition = new Vector3 { x = 0f, y = 0f, z = PropLayout.SmokeZ };

                var tobacco = new GameObject("Tobacco");
                tobacco.transform.SetParent(root, false);
                tobacco.transform.localPosition = new Vector3 { x = 0f, y = 0f, z = PropLayout.PaperEnd };
                tobacco.AddComponent<MeshFilter>().sharedMesh = ToMesh(CigaretteArt.Disc(r - 0.00005f), "tobacco");
                var tr = tobacco.AddComponent<MeshRenderer>();
                TobaccoMaterial = Clone(opaque, "tobacco", Tex("tobacco", CigaretteArt.Tobacco), UMath.ColorWhite, 0.02f);
                tr.sharedMaterial = TobaccoMaterial;
                tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                InWorldLight(tr);
                return copy;
            }
            catch
            {
                UnityEngine.Object.Destroy(copy);
                throw;
            }
        }

        private static float Length(string part) => PropLayout.CigaretteParts.First(p => p.Name == part).Length;

        private static Mesh _lighterBody, _lighterWheel;
        private static Material[] _lighterMaterials;
        private static Material _wheelMaterial;

        private static Mesh _gasCase, _gasWheel;
        private static Material _gas, _gasFrom;
        private static bool _gasFailed, _gasGame;

        /// <summary>The disposable lighter (LighterArt on its painted sheet). False if it can't be built: the plain one then.</summary>
        private static bool DressGasLighter(Transform model, Material opaque)
        {
            if (_gasFailed)
            {
                return false;
            }

            try
            {
                if (_gasCase == null || _gasWheel == null)
                {
                    var body = ToMesh(Prepared.Take("mesh_lighter", LighterArt.Case), "gas_lighter");
                    _gasWheel = ToMesh(Prepared.Take("mesh_lighter_wheel", LighterArt.Wheel), "gas_lighter_wheel");
                    _gasCase = body;
                }

                var material = GasMaterial(opaque);
                Fit(model, _gasCase, material);
                var wheel = Hierarchy.MeshChild(model, "Wheel");
                wheel.localPosition = new Vector3 { x = CigaretteArt.WheelCentre[0], y = CigaretteArt.WheelCentre[1], z = CigaretteArt.WheelCentre[2] };
                Fit(wheel, _gasWheel, material);
                return true;
            }
            catch (Exception ex)
            {
                _gasFailed = true;
                SmokerPlugin.Logger.LogWarning($"Smoker: could not build the disposable lighter, using the plain one: {ex.Message}");
                return false;
            }
        }

        private static void Fit(Transform part, Mesh mesh, Material material)
        {
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterials = new[] { material };
        }

        /// <summary>The lighter's sheet in the Zibbo's material (the game's shader, its steel and its reflections; the plastic has little gloss in the
        /// sheet's alpha), in the matchbox's until that is loaded, or in Standard with neither.</summary>
        private static Material GasMaterial(Material opaque)
        {
            var (colour, normal) = CigarLook.LighterMaps();
            var steel = ToolLook.SteelDonor;
            if (steel == null)
            {
                var game = GameFinish.Sheet("gas_lighter", () => colour, () => normal, UMath.ColorWhite);
                if (game != null)
                {
                    return game;
                }
            }

            // (a new raid's Zibbo: the last one's shader went with its bundles)
            if (_gas == null || steel != _gasFrom || steel == null && _gasGame)
            {
                if (_gas != null)
                {
                    UnityEngine.Object.Destroy(_gas);
                }

                _gas = steel != null ? ToolLook.GoldOf(steel, "gas_lighter", colour, normal) : Clone(opaque, "gas_lighter", colour, UMath.ColorWhite, 0.45f, 0.1f);
                (_gasFrom, _gasGame) = (steel, steel != null);
            }

            return _gas;
        }

        /// <summary>The held lighter's model. The plain one, when the detailed one can't be built: plastic body, chrome hood with vents and nozzle, the wheel fork, the gas
        /// lever, and a knurled wheel ("Wheel", turned by FlameFx on each strike). In the Crickent model's frame and
        /// scale (the caller scales "Model" by the hand scale). False if it couldn't be built.</summary>
        public static bool DressLighter(Transform model, Material opaque)
        {
            if (DressGasLighter(model, opaque))
            {
                return true;
            }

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
                        Clone(opaque, "lighter_body", Tex("plastic", CigaretteArt.Plastic, true), new Color { r = 0.62f, g = 0.07f, b = 0.05f, a = 1f }, 0.72f),
                        Clone(opaque, "lighter_hood", Tex("hood", CigaretteArt.Hood, true), new Color { r = 0.92f, g = 0.92f, b = 0.94f, a = 1f }, 0.78f, 1f),
                        Clone(opaque, "lighter_lever", Tex("plastic", CigaretteArt.Plastic, true), new Color { r = 0.11f, g = 0.11f, b = 0.12f, a = 1f }, 0.45f),
                    };
                    var wheelMaterial = Clone(opaque, "lighter_wheel", Tex("wheel", CigaretteArt.Wheel, true), new Color { r = 0.8f, g = 0.8f, b = 0.82f, a = 1f }, 0.5f, 0.9f);
                    (_lighterBody, _lighterWheel, _lighterMaterials, _wheelMaterial) = (body, wheelMesh, materials, wheelMaterial);
                }

                model.GetComponent<MeshFilter>().sharedMesh = _lighterBody;
                model.GetComponent<MeshRenderer>().sharedMaterials = _lighterMaterials;
                var wheel = Hierarchy.MeshChild(model, "Wheel");
                wheel.localPosition = new Vector3 { x = CigaretteArt.WheelCentre[0], y = CigaretteArt.WheelCentre[1], z = CigaretteArt.WheelCentre[2] };
                wheel.GetComponent<MeshFilter>().sharedMesh = _lighterWheel;
                wheel.GetComponent<MeshRenderer>().sharedMaterial = _wheelMaterial;
                return true;
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: could not build the detailed lighter, using the Crickent model: {ex.Message}");
                return false;
            }
        }

        private static Shader Find(string name, Shader fallback)
        {
            var s = Shader.Find(name);
            return s != null && s.isSupported ? s : fallback;
        }

        /// <summary>The soft round smoke particle (tip plume, breath wisps): legacy alpha-blended particles, the bundle's smoke shader.</summary>
        public static Material SmokeMaterial(Material template)
        {
            if (_smoke == null && template != null)
            {
                _smoke = (new Material(template) { name = "smoker_tip_smoke", mainTexture = Tex("smoke", CigaretteArt.Smoke) }).KeepLoaded();
                if (_smoke.HasProperty("_TintColor"))
                {
                    _smoke.SetColor("_TintColor", new Color { r = 0.5f, g = 0.5f, b = 0.5f, a = 0.5f });
                }

                UnityEngine.Object.DontDestroyOnLoad(_smoke);
            }

            return _smoke;
        }

        private static Material _puff;
        /// <summary>The exhaled cloud's puffs, same shader as the smoke.</summary>
        public static Material PuffMaterial(Material template)
        {
            if (_puff == null && template != null)
            {
                var sheet = Tex("puff_sheet", CigaretteArt.PuffSheet);
                sheet.wrapModeU = TextureWrapMode.Clamp;         // a sheet of tiles: never wrap into the next one
                _puff = (new Material(template) { name = "smoker_exhale_puff", mainTexture = sheet }).KeepLoaded();
                if (_puff.HasProperty("_TintColor"))
                {
                    _puff.SetColor("_TintColor", new Color { r = 0.5f, g = 0.5f, b = 0.5f, a = 0.5f });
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
                _flame = (new Material(template) { name = "smoker_flame", mainTexture = Tex("flame", CigaretteArt.Flame) }).KeepLoaded();
                if (additive != null)
                {
                    _flame.shader = additive;
                }

                if (_flame.HasProperty("_TintColor"))
                {
                    // neutral: the additive shader doubles colour and tint, so 0.5 leaves FlameFx's vertex colours as they are
                    _flame.SetColor("_TintColor", new Color { r = 0.5f, g = 0.5f, b = 0.5f, a = 0.5f });
                }

                Whole(_flame);
                _flame.renderQueue = 3100;
                UnityEngine.Object.DontDestroyOnLoad(_flame);
                SmokerPlugin.Logger.LogInfo($"Smoker: flame drawn with {_flame.shader.name}");
            }

            return _flame;
        }

        /// <summary>A torch flame's root cone (FlameFx, FlameStyle.Rooted): the particles' own alpha blending, just under the rest of the flame.</summary>
        public static Material FlameRootMaterial(Material template)
        {
            if (_flameRoot == null && template != null)
            {
                _flameRoot = (new Material(template) { name = "smoker_flame_root", mainTexture = Tex("flame_root", CigaretteArt.FlameRoot) }).KeepLoaded();
                if (_flameRoot.HasProperty("_TintColor"))
                {
                    _flameRoot.SetColor("_TintColor", new Color { r = 0.5f, g = 0.5f, b = 0.5f, a = 0.5f });
                }

                Whole(_flameRoot);
                _flameRoot.renderQueue = 3099;
                UnityEngine.Object.DontDestroyOnLoad(_flameRoot);
            }

            return _flameRoot;
        }

        /// <summary>Soft particles fade whatever is drawn within a metre in front of something solid: a flame a centimetre off its lighter, a hand
        /// or the cigarette all but went out there, and showed whole only against a far wall (2026-12-26: the SurvL's seemed to burn at the far
        /// edge of its head, the part over the head gone). With the fade this short it is whole everywhere, as TipGlow's.</summary>
        private static void Whole(Material m)
        {
            if (m.HasProperty("_InvFade"))
            {
                m.SetFloat("_InvFade", 1e6f);
            }
            else
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: {m.shader.name} has no _InvFade: soft particles can still fade {m.name}");
            }
        }

        public static Material SparkMaterial(Material template)
        {
            if (_spark == null && template != null)
            {
                _spark = (new Material(FlameMaterial(template)) { name = "smoker_spark", mainTexture = Tex("spark", CigaretteArt.Spark) }).KeepLoaded();
                if (_spark.HasProperty("_TintColor"))
                {
                    _spark.SetColor("_TintColor", new Color { r = 1f, g = 0.85f, b = 0.6f, a = 0.5f });
                }

                UnityEngine.Object.DontDestroyOnLoad(_spark);
            }

            return _spark;
        }

    }
}
