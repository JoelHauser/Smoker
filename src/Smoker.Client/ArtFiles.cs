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
        /// `fallbackAlpha`); a value replaces the alpha everywhere. wrapU: repeat round a cylinder (the cigarette's u).</summary>
        public static Texture2D Colour(string file, float? gloss, float fallbackAlpha, bool wrapU = false)
        {
            var key = $"c|{file}|{gloss?.ToString("0.###") ?? "file"}|{fallbackAlpha:0.###}|{wrapU}";
            return Get(key, file, pixels =>
            {
                var (px, w, h, hasAlpha) = pixels;
                var a = (byte)Mathf.RoundToInt(Mathf.Clamp01(gloss ?? fallbackAlpha) * 255f);
                if (gloss.HasValue || !hasAlpha)
                {
                    for (var i = 0; i < px.Length; i++)
                    {
                        px[i].a = a;
                    }
                }

                var t = Build(px, w, h, false, "smoker_art_" + Path.GetFileNameWithoutExtension(file));
                t.wrapModeU = wrapU ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                t.wrapModeV = TextureWrapMode.Clamp;
                return t;
            });
        }

        private static readonly Dictionary<string, CigaretteArt.Image> Images = new Dictionary<string, CigaretteArt.Image>(StringComparer.OrdinalIgnoreCase);

        /// <summary>An art file's pixels (rows from the bottom, like CigaretteArt's images), for art composed in code (the single
        /// cigarette's atlas). Null when the file is missing or unreadable (reported once).</summary>
        public static CigaretteArt.Image Pixels(string file)
        {
            if (string.IsNullOrEmpty(file))
            {
                return null;
            }

            if (Images.TryGetValue(file, out var cached))
            {
                return cached;
            }

            CigaretteArt.Image image = null;
            Get("p|" + file, file, pixels =>
            {
                var (px, w, h, _) = pixels;
                image = new CigaretteArt.Image(w, h);
                for (var i = 0; i < px.Length; i++)
                {
                    image.Rgba[i * 4] = px[i].r;
                    image.Rgba[i * 4 + 1] = px[i].g;
                    image.Rgba[i * 4 + 2] = px[i].b;
                    image.Rgba[i * 4 + 3] = px[i].a;
                }

                return null;
            });
            Images[file] = image;
            return image;
        }

        /// <summary>A tangent-space normal map as painted (RGB = XYZ, green up, as Unity and most bakers write it), converted
        /// to the layout the game's shaders unpack (r 1, g = Y, b = Y, a = X; the vanilla scrap_n is stored that way).</summary>
        public static Texture2D Normal(string file)
        {
            return Get("n|" + file, file, pixels =>
            {
                var (px, w, h, _) = pixels;
                for (var i = 0; i < px.Length; i++)
                {
                    var p = px[i];
                    px[i] = new Color32(255, p.g, p.g, p.r);
                }

                var t = Build(px, w, h, true, "smoker_art_n_" + Path.GetFileNameWithoutExtension(file));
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
                    px[i] = new Color32(255, 128, 128, 128);
                }

                _flatNormal = Build(px, 4, 4, true, "smoker_flat_normal");
            }

            return _flatNormal;
        }

        private static Texture2D Build(Color32[] px, int w, int h, bool linear, string name)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, linear) { name = name, anisoLevel = 4, filterMode = FilterMode.Trilinear };
            t.SetPixels32(px);
            t.Apply(true, true);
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
                    tmp = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!ImageConversion.LoadImage(tmp, File.ReadAllBytes(path), false))
                    {
                        Report(file, $"art file {path} is not a readable PNG/JPG: keeping the default look");
                    }
                    else
                    {
                        var hasAlpha = tmp.format != TextureFormat.RGB24 && tmp.format != TextureFormat.RGB565 && tmp.format != TextureFormat.DXT1;
                        result = make((tmp.GetPixels32(), tmp.width, tmp.height, hasAlpha));
                        SmokerPlugin.Log.LogInfo($"Smoker: art {file} loaded ({tmp.width}x{tmp.height}{(hasAlpha ? ", with alpha" : "")})");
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
                SmokerPlugin.Log.LogWarning("Smoker: " + message);
            }
        }

        /// <summary>A "#RRGGBB" colour, or null.</summary>
        public static Color? Hex(string hex) =>
            !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out var c) ? c : (Color?)null;
    }
}
