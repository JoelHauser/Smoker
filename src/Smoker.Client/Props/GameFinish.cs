using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The ordinary cigarette in the game's own shader. Its parts were the bundle's Standard materials, which answer
    /// EFT's lighting differently from the hands and lighter beside them. The game's classic matchbox (paper and cardboard
    /// in p0/Reflective/Bumped Specular) lends its material: shader, cubemap, stencil and thermal settings stay the
    /// matchbox's, the maps, colour and gloss are the part's own. The ash and the coal stay Standard: they glow, and the
    /// game's shader doesn't. Cigarettes keep Standard whenever the matchbox isn't loaded.</summary>
    internal static class GameFinish
    {
        private const string Family = "p0/Reflective/Bumped Specular";
        private static readonly string[] Parts = { "Paper", "Filter", "FilterStain", "Band", "Tobacco", "Scorch" };
        private static readonly Dictionary<(Material, int), Material> Made = new Dictionary<(Material, int), Material>();
        /// <summary>Maps whose alpha is already their gloss (look.cigaretteGloss), kept as painted.</summary>
        public static readonly HashSet<Texture2D> OwnGloss = new HashSet<Texture2D>();

        private static Material _donor;
        private static bool _failed;

        /// <summary>The template's own scorch material: ApplyBrand puts every other part's Standard material back each smoke.</summary>
        public static Material StandardScorch;

        /// <summary>The gloss the shader reads from the colour map's alpha, for a Standard gloss and metal (0..1). The matchbox's
        /// own map averages 0.05 and peaks at 0.47; ours are opaque (alpha 1: paper like glass). Pure, for tests.</summary>
        public static float Alpha(float gloss, float metallic)
        {
            gloss = Math.Max(0f, Math.Min(1f, gloss));
            metallic = Math.Max(0f, Math.Min(1f, metallic));
            return Math.Min(0.47f, 0.02f + 0.38f * gloss * gloss + 0.25f * metallic * gloss);
        }

        /// <summary>The ash and the coal: their surface in the game's shader (hands stencil: winter snow stays off, as on the
        /// paper) with TipGlow drawing their glow, or Standard (glowing itself) with no matchbox or no glow shader.</summary>
        private static void DressGlowing(Transform cigarette, Material donor)
        {
            foreach (var (name, standard) in new[] { ("Ash", CigaretteLook.AshMaterial), ("Ember", CigaretteLook.EmberMaterial) })
            {
                var r = cigarette.Find(name)?.GetComponent<Renderer>();
                if (r == null || standard == null)
                {
                    continue;
                }

                var want = standard;
                if (donor != null && TipGlow.Available)
                {
                    want = Make(standard, donor, name, 0);
                    TipGlow.Track(r, standard);
                }

                if (r.sharedMaterial != want)
                {
                    r.sharedMaterial = want;
                }
            }
        }

        /// <summary>After ApplyBrand (which has just put the smoke's own Standard materials on), before ApplyGolden.</summary>
        public static void Apply(Transform cigarette, int wear)
        {
            if (cigarette == null)
            {
                return;
            }

            try
            {
                // the pooled cigarette may still wear last raid's clone, whose shader went with that raid's bundles
                var scorch = cigarette.Find("Scorch")?.GetComponent<Renderer>();
                if (scorch != null && StandardScorch != null)
                {
                    scorch.sharedMaterial = StandardScorch;
                }

                var donor = Donor();
                DressGlowing(cigarette, _failed ? null : donor);
                if (donor == null || _failed)
                {
                    return;
                }

                // all of them made before any is put on: never a half-converted cigarette
                var ready = new List<(Renderer Part, Material Material)>();
                foreach (var part in Parts)
                {
                    var r = cigarette.Find(part)?.GetComponent<Renderer>();
                    var from = r != null ? r.sharedMaterial : null;
                    if (from != null && !from.name.EndsWith("_game") && from.HasProperty("_Glossiness") && from.HasProperty("_MainTex"))
                    {
                        ready.Add((r, Make(from, donor, part, wear)));
                    }
                }

                foreach (var (part, material) in ready)
                {
                    part.sharedMaterial = material;
                }
            }
            catch (Exception ex)
            {
                _failed = true;
                SmokerPlugin.Logger.LogWarning($"Smoker: cigarettes keep the Standard shader: {ex.Message}");
            }
        }

        /// <summary>Plain card in the game's shader (the pack's inside: it was the bundle's Standard beside walls in the game's), or null
        /// while the matchbox isn't loaded.</summary>
        public static Material Card(Material standard)
        {
            try
            {
                var donor = Donor();
                return donor == null || _failed ? null : Make(standard, donor, "Card", 0);
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: the pack's inside keeps the Standard shader: {ex.Message}");
                return null;
            }
        }

        /// <summary>A painted sheet of Smoker's own (its gloss already in the colour's alpha, its normals already packed) in the game's
        /// shader, one per name until the donor changes, or null while the matchbox isn't loaded.</summary>
        internal static Material Sheet(string name, Func<Texture2D> colour, Func<Texture2D> normal, Color tint)
        {
            var donor = _failed ? null : Donor();
            if (donor == null)
            {
                return null;
            }

            if (Sheets.TryGetValue(name, out var m) && m != null)
            {
                return m;
            }

            m = (new Material(donor) { name = "smoker_" + name + "_game" }).KeepLoaded();
            foreach (var (map, texture) in new[] { ("_MainTex", colour()), ("_BumpMap", normal()) })
            {
                m.SetTexture(map, texture);
                m.SetTextureScale(map, UMath.Vector2One);
                m.SetTextureOffset(map, UMath.Vector2Zero);
            }

            if (m.HasProperty("_Color"))
            {
                m.SetColor("_Color", tint);
            }

            HandsStencil.Mark(m);
            UnityEngine.Object.DontDestroyOnLoad(m);
            Sheets[name] = m;
            return m;
        }

        private static readonly Dictionary<string, Material> Sheets = new Dictionary<string, Material>();

        /// <summary>The matchbox's material is loaded: cigarettes can be put in the game's shader (SmokeWarmup waits for it).</summary>
        public static bool HasDonor => !_failed && Donor() != null;

        private static Material Donor()
        {
            var mats = GameModels.FinishDonor;
            var m = mats != null && mats.Length > 0 ? mats[0] : null;
            if (m == null || m.shader == null || !m.shader.isSupported || m.shader.name != Family || !m.HasProperty("_MainTex") ||
                !m.HasProperty("_BumpMap") || !m.HasProperty("_SpecColor") || !m.HasProperty("_ReflectColor"))
            {
                return null;
            }

            if (!Il2CppHelpers.Same(m, _donor))
            {
                // a new raid's matchbox: the last one's clones went with its bundles
                foreach (var old in Made.Values.Concat(Sheets.Values))
                {
                    if (old != null)
                    {
                        UnityEngine.Object.Destroy(old);
                    }
                }

                Made.Clear();
                Sheets.Clear();
                _donor = m;
                SmokerPlugin.Logger.LogInfo($"Smoker: cigarettes in the game's shader ({m.shader.name}, from the matchbox)");
            }

            return m;
        }

        /// <summary>One material per part and wear, shared by the cigarettes that have both and never edited: nothing of one
        /// cigarette's can reach another's.</summary>
        private static Material Make(Material from, Material donor, string part, int wear)
        {
            var worn = part == "Paper" || part == "Filter" || part == "FilterStain";
            var key = (from, worn ? wear : -1);
            if (Made.TryGetValue(key, out var made) && made != null)
            {
                return made;
            }

            var gloss = Alpha(from.GetFloat("_Glossiness"), from.HasProperty("_Metallic") ? from.GetFloat("_Metallic") : 0f);
            var m = (new Material(donor) { name = from.name + "_game" }).KeepLoaded();
            m.SetTexture("_MainTex", WithGloss(from.GetTexture("_MainTex")?.TryCast<Texture2D>(), gloss, worn ? part : null, wear));
            m.SetTextureScale("_MainTex", from.GetTextureScale("_MainTex"));
            m.SetTextureOffset("_MainTex", from.GetTextureOffset("_MainTex"));
            m.SetTexture("_BumpMap", part == "Paper" ? WearNormal(wear, false) : part == "Filter" || part == "FilterStain" ? WearNormal(wear, true) : ToolLook.FlatNormal);
            m.SetTextureScale("_BumpMap", UMath.Vector2One);
            m.SetTextureOffset("_BumpMap", UMath.Vector2Zero);
            if (m.HasProperty("_Color"))
            {
                m.SetColor("_Color", from.HasProperty("_Color") ? from.GetColor("_Color") : UMath.ColorWhite);
            }

            HandsStencil.Mark(m);
            UnityEngine.Object.DontDestroyOnLoad(m);
            Made[key] = m;
            return m;
        }

        internal static Texture2D WearNormal(int wear, bool filter) =>
            CigaretteLook.Tex($"wear_{(filter ? "filter" : "paper")}_{wear}", () => CigaretteArt.WearNormal(wear, filter), false, true);

        private static readonly Dictionary<(Texture2D, int, string, int), Texture2D> Glossed = new Dictionary<(Texture2D, int, string, int), Texture2D>();

        /// <summary>The map with `gloss` in its alpha (once per map, kept for the session). Through a render texture: ours were
        /// uploaded without a readable copy.</summary>
        private static Texture2D WithGloss(Texture2D map, float gloss, string worn, int wear)
        {
            if (map == null)
            {
                throw new InvalidOperationException("a cigarette part has no colour map");
            }

            var key = (map, UMath.RoundToInt(gloss * 255f), worn, worn != null ? wear : -1);
            if (Glossed.TryGetValue(key, out var known) && known != null)
            {
                return known;
            }

            var rt = RenderTexture.GetTemporary(map.width, map.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var active = RenderTexture.active;
            Texture2D copy;
            try
            {
                Graphics.Blit(map, rt);
                RenderTexture.active = rt;
                copy = (new Texture2D(map.width, map.height, TextureFormat.RGBA32, true, false)
                {
                    name = map.name + "_gloss",
                    wrapModeU = map.wrapModeU,
                    wrapModeV = map.wrapModeV,
                    filterMode = map.filterMode,
                    anisoLevel = map.anisoLevel,
                }).KeepLoaded();
                copy.ReadPixels(new Rect(0f, 0f, map.width, map.height), 0, 0, false);
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(rt);
            }

            var pixels = copy.GetPixels32();
            var painted = OwnGloss.Contains(map);
            for (var i = 0; i < pixels.Length; i++)
            {
                // never shinier than the matchbox's own shiniest (0.47)
                var px = pixels[i];
                px.a = painted ? Math.Min(px.a, (byte)120) : (byte)key.Item2;
                pixels[i] = px;
            }

            if (worn != null)
            {
                var bytes = new byte[pixels.Length * 4];
                for (var i = 0; i < pixels.Length; i++)
                {
                    (bytes[i * 4], bytes[i * 4 + 1], bytes[i * 4 + 2]) = (pixels[i].r, pixels[i].g, pixels[i].b);
                }

                // (the filter's end: three quarters of its map are its side, the rest its face)
                CigaretteArt.LayWear(bytes, copy.width, copy.height, CigaretteArt.Wear(wear, worn != "Paper"), worn == "FilterStain" ? 0.75f : 1f);
                for (var i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = new Color32 { r = bytes[i * 4], g = bytes[i * 4 + 1], b = bytes[i * 4 + 2], a = pixels[i].a };
                }
            }

            copy.SetPixels32(pixels);
            copy.Apply(true, true);
            UnityEngine.Object.DontDestroyOnLoad(copy);
            Glossed[key] = copy;
            return copy;
        }
    }
}
