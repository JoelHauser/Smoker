using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Art files a variant names (BepInEx/plugins/Smoker/art): loaded once per file and use, kept for the session,
    /// shared by every model of that variant. A missing or unreadable file is reported once and the caller keeps its
    /// default look. Colour art is sRGB; normal maps are linear and converted to the game's packed layout.</summary>
    internal static class ArtFiles
    {
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> Reported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static Texture2D _flatNormal;

        public static string Folder => Path.Combine(BepInEx.Paths.PluginPath, "Smoker", "art");

        /// <summary>The vanilla packs' gloss: the mean alpha of their artwork in the scrap_d atlas (0.18; EFT's
        /// p0/Reflective/Bumped Specular reads _MainTex alpha as gloss and reflection strength).</summary>
        public const float VanillaPackGloss = 0.18f;

        /// <summary>Colour art (sRGB, mipmapped). gloss: null keeps the file's own alpha (a file without alpha gets
        /// `fallbackAlpha`); a value replaces the alpha everywhere. wrapU: repeat round a cylinder (the cigarette's u). compress: a quarter of the memory, for the big
        /// cigar box sheets.</summary>
        public static Texture2D Colour(string file, float? gloss, float fallbackAlpha, bool wrapU = false, bool compress = false)
        {
            var key = $"c|{file}|{gloss?.ToString("0.###") ?? "file"}|{fallbackAlpha:0.###}|{wrapU}|{compress}";
            return Get(key, file, pixels =>
            {
                var (px, w, h, hasAlpha) = pixels;
                var a = (byte)UMath.RoundToInt(UMath.Clamp01(gloss ?? fallbackAlpha) * 255f);
                if (gloss.HasValue || !hasAlpha)
                {
                    for (var i = 0; i < px.Length; i++)
                    {
                        px[i].a = a;
                    }
                }

                var t = Build(px, w, h, false, "smoker_art_" + Path.GetFileNameWithoutExtension(file), compress);
                t.wrapModeU = wrapU ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                t.wrapModeV = TextureWrapMode.Clamp;
                return t;
            });
        }

        /// <summary>A tangent-space normal map as painted (RGB = XYZ, green up, as Unity and most bakers write it), converted
        /// to the layout the game's shaders unpack (r 1, g = Y, b = Y, a = X; the vanilla scrap_n is stored that way).</summary>
        public static Texture2D Normal(string file, bool compress = false)
        {
            return Get($"n|{file}|{compress}", file, pixels =>
            {
                var (px, w, h, _) = pixels;
                for (var i = 0; i < px.Length; i++)
                {
                    var p = px[i];
                    px[i] = new Color32 { r = 255, g = p.g, b = p.g, a = p.r };
                }

                var t = Build(px, w, h, true, "smoker_art_n_" + Path.GetFileNameWithoutExtension(file), compress);
                t.wrapMode = TextureWrapMode.Clamp;
                return t;
            });
        }

        /// <summary>A flat normal in the game's packed layout: a pack drawn with Smoker's own UVs must not sample the shared
        /// atlas's normal map (that would put other items' bumps on it).</summary>
        public static Texture2D FlatNormal()
        {
            if (_flatNormal == null)
            {
                var px = new Color32[16];
                for (var i = 0; i < px.Length; i++)
                {
                    px[i] = new Color32 { r = 255, g = 128, b = 128, a = 128 };
                }

                _flatNormal = Build(px, 4, 4, true, "smoker_flat_normal");
            }

            return _flatNormal;
        }

        private static Texture2D Build(Color32[] px, int w, int h, bool linear, string name, bool compress = false)
        {
            var t = (new Texture2D(w, h, TextureFormat.RGBA32, true, linear) { name = name, anisoLevel = 4, filterMode = FilterMode.Trilinear }).KeepLoaded();
            t.SetPixels32(px);
            if (compress && w % 4 == 0 && h % 4 == 0)
            {
                t.Apply(true, false);
                t.Compress(true);
                t.Apply(false, true);
            }
            else
            {
                t.Apply(true, true);
            }

            UnityEngine.Object.DontDestroyOnLoad(t);
            return t;
        }

        private static Texture2D Get(string key, string file, Func<(Color32[], int, int, bool), Texture2D> make)
        {
            if (string.IsNullOrEmpty(file))
            {
                return null;
            }

            if (Cache.TryGetValue(key, out var cached))
            {
                return cached;
            }

            Texture2D result = null;
            var path = Path.Combine(Folder, file);
            Texture2D tmp = null;
            try
            {
                if (!File.Exists(path))
                {
                    Report(file, $"art file {path} not found: keeping the default look");
                }
                else
                {
                    tmp = (new Texture2D(2, 2, TextureFormat.RGBA32, false)).KeepLoaded();     // a temporary, destroyed below
                    if (!ImageConversion.LoadImage(tmp, File.ReadAllBytes(path), false))
                    {
                        Report(file, $"art file {path} is not a readable PNG/JPG: keeping the default look");
                    }
                    else
                    {
                        var hasAlpha = tmp.format != TextureFormat.RGB24 && tmp.format != TextureFormat.RGB565 && tmp.format != TextureFormat.DXT1;
                        result = make((tmp.GetPixels32(), tmp.width, tmp.height, hasAlpha));
                        SmokerPlugin.Logger.LogInfo($"Smoker: art {file} loaded ({tmp.width}x{tmp.height}{(hasAlpha ? ", with alpha" : "")})");
                    }
                }
            }
            catch (Exception ex)
            {
                Report(file, $"art file {path} could not be read ({ex.Message}): keeping the default look");
                result = null;
            }
            finally
            {
                if (tmp != null)
                {
                    UnityEngine.Object.Destroy(tmp);
                }
            }

            Cache[key] = result;
            return result;
        }

        private static void Report(string key, string message)
        {
            if (Reported.Add(key))
            {
                SmokerPlugin.Logger.LogWarning("Smoker: " + message);
            }
        }

        /// <summary>A "#RRGGBB" colour, or null.</summary>
        public static Color? Hex(string hex) =>
            !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c) ? c : (Color?)null;
    }
}
