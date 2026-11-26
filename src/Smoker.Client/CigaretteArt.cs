using System;
using System.Collections.Generic;

namespace Smoker.Client
{
    /// <summary>Procedural textures and meshes for the cigarette, the lighter, the flame and the smoke, as plain arrays
    /// (no UnityEngine types, so tools/art can build and view them outside the game). CigaretteLook turns them into
    /// Unity assets. Texture rows start at the bottom (v = 0), RGBA bytes; u wraps round a cylinder's circumference.
    /// Mesh triangles are wound so cross(b - a, c - a) is the outward normal (Unity's front face).</summary>
    internal static partial class CigaretteArt
    {
        // --- noise --------------------------------------------------------------------------------------------

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                var h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>Value noise, 0..1, periodic in x with period px cells (0: not periodic).</summary>
        public static float Noise(float x, float y, int seed, int px = 0)
        {
            var x0 = (int)Math.Floor(x);
            var y0 = (int)Math.Floor(y);
            float fx = x - x0, fy = y - y0;
            int Wrap(int v) => px > 0 ? ((v % px) + px) % px : v;
            var a = Hash(Wrap(x0), y0, seed);
            var b = Hash(Wrap(x0 + 1), y0, seed);
            var c = Hash(Wrap(x0), y0 + 1, seed);
            var d = Hash(Wrap(x0 + 1), y0 + 1, seed);
            var u = Smooth(fx);
            var v = Smooth(fy);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }

        /// <summary>Fractal noise, 0..1. u in 0..1 wraps (periodic) when wrap is true; frequencies are cells across u/v.</summary>
        public static float Fbm(float u, float v, float fu, float fv, int octaves, int seed, bool wrap = true)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (var o = 0; o < octaves; o++)
            {
                var cu = fu * (1 << o);
                var cv = fv * (1 << o);
                sum += amp * Noise(u * cu, v * cv, seed + o * 17, wrap ? (int)Math.Round(cu) : 0);
                norm += amp;
                amp *= 0.5f;
            }

            return sum / norm;
        }

        private static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

        private static float Step(float a, float b, float x) => Smooth(Clamp01((x - a) / (b - a)));

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        // --- textures -----------------------------------------------------------------------------------------

        public sealed class Image
        {
            public readonly int Width, Height;
            public readonly byte[] Rgba;

            public Image(int w, int h)
            {
                Width = w;
                Height = h;
                Rgba = new byte[w * h * 4];
            }

            public void Set(int x, int y, float r, float g, float b, float a = 1f)
            {
                var i = (y * Width + x) * 4;
                Rgba[i] = (byte)(Clamp01(r) * 255f + 0.5f);
                Rgba[i + 1] = (byte)(Clamp01(g) * 255f + 0.5f);
                Rgba[i + 2] = (byte)(Clamp01(b) * 255f + 0.5f);
                Rgba[i + 3] = (byte)(Clamp01(a) * 255f + 0.5f);
            }
        }

        private static Image Make(int w, int h, Func<float, float, float[]> f)
        {
            var img = new Image(w, h);
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var c = f((x + 0.5f) / w, (y + 0.5f) / h);
                    img.Set(x, y, c[0], c[1], c[2], c.Length > 3 ? c[3] : 1f);
                }
            }

            return img;
        }

        /// <summary>Cigarette paper (u round, v along the 49 mm): bright, faintly warm, fine fibres, laid lines, the
        /// glued seam. Clean: the shipped texture had brown blotches that read as dirt in first person.</summary>
        public static Image Paper() => Make(256, 512, (u, v) =>
        {
            var grain = Fbm(u, v, 64, 256, 2, 11) - 0.5f;
            var fibre = Fbm(u, v, 96, 12, 2, 12) - 0.5f;
            var laid = (float)Math.Cos(v * 2 * Math.PI * 60) * 0.006f;
            var l = 0.955f + grain * 0.025f + fibre * 0.03f + laid;
            var seam = Step(0.0f, 0.004f, u) * (1f - Step(0.028f, 0.034f, u));
            var glue = Math.Max(0f, 1f - Math.Abs(u - 0.031f) / 0.0035f);
            l -= seam * 0.018f + glue * 0.04f;
            return new[] { l, l * 0.993f, l * 0.968f };
        });

        // --- the golden cigarette (1 in 100) -------------------------------------------------------------------

        /// <summary>Where round the cigarette the SPT stamp sits (0..1 of a turn from its local +x toward +y): the side
        /// that faces the eye when the PMC brings it up to read it (tools/clips/golden.py reports it as "stamp u").</summary>
        public static float GoldStampU = 0.015f;

        /// <summary>The stamp's letters run toward the tip (true) or toward the filter (false): left to right as the
        /// PMC holds it up to read (golden.py reports which).</summary>
        public static bool GoldTextToTip = false;

        // the stamp: its centre this far past the filter joint (paper start), its half length (along) and half height
        // (round), mm. Clear of the burn: the paper is never burnt shorter than 7.35 mm (CigaretteBurn MaxBurn 0.85)
        public const float StampCentreMm = 4.0f, StampHalfAlongMm = 3.3f, StampHalfRoundMm = 1.75f, StampCornerMm = 0.18f;
        private const float PaperLengthMm = 49f;

        /// <summary>Polished gold paper (u round, v along the 49 mm from the filter end; metallic in the material): a faint
        /// brushed grain along its length and two fine engraved rings by the filter joint. The SPT stamp is its own decal
        /// (GoldStamp, StampMesh): printed on the paper it would squash with the burn-down (the paper is scaled) and
        /// would have to be metal too.</summary>
        public static Image GoldPaper() => Make(512, 1024, (u, v) =>
        {
            var brush = Fbm(u, v, 160, 6, 2, 41) - 0.5f;
            var grain = Fbm(u, v, 48, 96, 2, 42) - 0.5f;
            var k = 1f + brush * 0.10f + grain * 0.04f;
            var mm = v * PaperLengthMm;
            var ring = Math.Max(Line(mm, 0.45f, 0.07f), Line(mm, 0.8f, 0.07f));
            k *= 1f - ring * 0.5f;
            return new[] { 1.00f * k, 0.74f * k, 0.30f * k };
        });

        /// <summary>The golden cigarette's tipping paper (u round, v along the 23 mm): the cork print kept as a pattern in
        /// darker antique gold, so it still reads as a filter.</summary>
        public static Image GoldFilter() => Make(512, 512, (u, v) =>
        {
            var c = Cork(u, v, 1f);
            var l = (c[0] * 0.3f + c[1] * 0.59f + c[2] * 0.11f) / 0.6f;
            var k = 0.70f + 0.45f * l;
            return new[] { 0.86f * k, 0.62f * k, 0.26f * k };
        });

        private static float Line(float x, float at, float halfWidth) => 1f - Step(halfWidth * 0.5f, halfWidth * 1.5f, Math.Abs(x - at));

        /// <summary>The SPT stamp's texture (u along the cigarette, toward the tip; v round it), drawn after the SPT logo:
        /// a slate-blue plate, darker at the top and lighter toward the lower right with a soft diagonal sheen, a thin
        /// light border, and "SPT" in squared bold letters with chamfered corners, light grey shading darker toward their
        /// feet, a faint dark edge. Alpha 0 outside the plate (the decal's mesh has the same outline).</summary>
        public static Image GoldStamp() => Make(512, 256, (u, v) =>
        {
            var x = (u * 2f - 1f) * StampHalfAlongMm;
            var y = (v * 2f - 1f) * StampHalfRoundMm;
            const float aa = 0.022f;
            var d = RoundBox(x, y, StampHalfAlongMm, StampHalfRoundMm, StampCornerMm);
            var fx = x / StampHalfAlongMm;
            var fy = y / StampHalfRoundMm;
            var sheen = Step(-0.6f, 0.9f, fx * 0.45f - fy * 0.55f);
            float r = Lerp(0.17f, 0.36f, sheen), g = Lerp(0.21f, 0.42f, sheen), b = Lerp(0.29f, 0.52f, sheen);
            r *= 1f - 0.18f * Step(0f, 1f, fy);
            g *= 1f - 0.18f * Step(0f, 1f, fy);
            b *= 1f - 0.14f * Step(0f, 1f, fy);
            var border = 1f - Step(0.045f, 0.045f + aa * 2f, Math.Abs(d + 0.10f));
            r = Lerp(r, 0.72f, border * 0.8f);
            g = Lerp(g, 0.76f, border * 0.8f);
            b = Lerp(b, 0.82f, border * 0.8f);
            var tx = GoldTextToTip ? x : -x;
            var ty = GoldTextToTip ? y : -y;
            const float scale = 2.3f / 3.6f;            // 2.3 mm cap height
            var dl = Letters(tx / scale, ty / scale) * scale;
            var ink = 1f - Step(-aa, aa, dl);
            var edge = 1f - Step(0.03f, 0.10f, -dl);     // the letters' rims a shade darker
            var lift = 0.5f + 0.5f * (ty / (1.15f));     // lighter at the top of the letters
            var li = Lerp(0.70f, 0.92f, Clamp01(lift)) * (1f - 0.16f * edge);
            r = Lerp(r, li, ink);
            g = Lerp(g, li * 1.01f, ink);
            b = Lerp(b, li * 1.04f, ink);
            return new[] { r, g, b, 1f - Step(-aa, aa, d) };
        });

        /// <summary>The stamp's mesh, in the cigarette's frame: a patch of a cylinder 0.06 mm proud of the paper, the
        /// plate's rounded outline (grid points outside it pulled onto it), centred StampCentreMm past `paperStart` (m,
        /// the paper's start along z) at GoldStampU round. uv as GoldStamp.</summary>
        public static Mesh StampMesh(float paperStart, float radius = 0.00396f)
        {
            var m = new Mesh();
            const int nx = 40, ny = 20;
            var centreAng = GoldStampU * 2.0 * Math.PI;
            var grid = new int[nx + 1, ny + 1];
            for (var i = 0; i <= nx; i++)
            {
                for (var j = 0; j <= ny; j++)
                {
                    var x = (i / (float)nx * 2f - 1f) * StampHalfAlongMm;
                    var y = (j / (float)ny * 2f - 1f) * StampHalfRoundMm;
                    // outside the rounded corners: onto the outline
                    var cx = Math.Max(Math.Abs(x) - (StampHalfAlongMm - StampCornerMm), 0f);
                    var cy = Math.Max(Math.Abs(y) - (StampHalfRoundMm - StampCornerMm), 0f);
                    var cl = (float)Math.Sqrt(cx * cx + cy * cy);
                    if (cl > StampCornerMm)
                    {
                        x = Math.Sign(x) * (StampHalfAlongMm - StampCornerMm + cx / cl * StampCornerMm);
                        y = Math.Sign(y) * (StampHalfRoundMm - StampCornerMm + cy / cl * StampCornerMm);
                    }

                    var ang = centreAng + y / 1000f / radius;
                    var z = paperStart + (StampCentreMm + x) / 1000f;
                    var n = new V3((float)Math.Cos(ang), (float)Math.Sin(ang), 0f);
                    grid[i, j] = m.Add(new V3(n.X * radius, n.Y * radius, z), n, x / (2f * StampHalfAlongMm) + 0.5f, y / (2f * StampHalfRoundMm) + 0.5f);
                }
            }

            for (var i = 0; i < nx; i++)
            {
                for (var j = 0; j < ny; j++)
                {
                    m.Quad(grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]);
                }
            }

            return m;
        }

        private static float RoundBox(float x, float y, float hx, float hy, float rad)
        {
            var qx = Math.Abs(x) - hx + rad;
            var qy = Math.Abs(y) - hy + rad;
            var ox = Math.Max(qx, 0f);
            var oy = Math.Max(qy, 0f);
            return (float)Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0f) - rad;
        }

        private static float Segment(float x, float y, float ax, float ay, float bx, float by)
        {
            float px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay;
            var t = Math.Max(0f, Math.Min(1f, (px * dx + py * dy) / (dx * dx + dy * dy)));
            px -= dx * t;
            py -= dy * t;
            return (float)Math.Sqrt(px * px + py * py);
        }

        private static float Box(float x, float y, float x0, float y0, float x1, float y1)
        {
            var qx = Math.Max(x0 - x, x - x1);
            var qy = Math.Max(y0 - y, y - y1);
            var ox = Math.Max(qx, 0f);
            var oy = Math.Max(qy, 0f);
            return (float)Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0f);
        }

        /// <summary>A corner at (ax, ay) cut off at 45 degrees, `c` along each side: the distance outside the cut (the
        /// outward diagonal is (sx, sy)).</summary>
        private static float Chamfer(float x, float y, float ax, float ay, float sx, float sy, float c) =>
            (sx * (x - ax) + sy * (y - ay) + c) / 1.41421f;

        /// <summary>Signed distance (in units of a 3.6 cap height, negative inside) to "SPT" in the logo's squared bold
        /// letters with chamfered outer corners, centred on the origin, x along the line of text, y up.</summary>
        private static float Letters(float x, float y)
        {
            const float h = 3.6f, w = 2.75f, gap = 0.42f, t = 0.82f, c = 0.55f;   // cap height, width, spacing, stroke, chamfer
            var x0 = -(3f * w + 2f * gap) / 2f;
            var y0 = -h / 2f;
            var mid = (h - t) / 2f;
            // S: top, middle and bottom bars, the upper left and lower right uprights; outer corners chamfered
            var lx = x - x0;
            var ly = y - y0;
            var sd = Math.Min(Math.Min(Box(lx, ly, 0f, h - t, w, h), Box(lx, ly, 0f, mid, w, mid + t)), Box(lx, ly, 0f, 0f, w, t));
            sd = Math.Min(sd, Math.Min(Box(lx, ly, 0f, mid, t, h), Box(lx, ly, w - t, 0f, w, mid + t)));
            sd = Math.Max(sd, Math.Max(Chamfer(lx, ly, 0f, h, -1f, 1f, c), Chamfer(lx, ly, w, 0f, 1f, -1f, c)));
            sd = Math.Max(sd, Chamfer(lx, ly, w, h, 1f, 1f, c * 0.6f));
            sd = Math.Max(sd, Chamfer(lx, ly, 0f, 0f, -1f, -1f, c * 0.6f));
            // P: the stem, top and middle bars, the right upright of the bowl; its top right and bowl's lower right chamfered
            lx = x - (x0 + w + gap);
            var pd = Math.Min(Box(lx, ly, 0f, 0f, t, h), Math.Min(Box(lx, ly, 0f, h - t, w, h), Box(lx, ly, 0f, mid, w, mid + t)));
            pd = Math.Min(pd, Box(lx, ly, w - t, mid, w, h));
            pd = Math.Max(pd, Math.Max(Chamfer(lx, ly, w, h, 1f, 1f, c), Chamfer(lx, ly, w, mid, 1f, -1f, c)));
            // T: the bar and the stem
            lx = x - (x0 + 2f * (w + gap));
            var td = Math.Min(Box(lx, ly, 0f, h - t, w, h), Box(lx, ly, (w - t) / 2f, 0f, (w + t) / 2f, h));
            return Math.Min(sd, Math.Min(pd, td));
        }

        private static float[] Cork(float u, float v, float vScale)
        {
            var mottle = Fbm(u, v * vScale, 7, 7, 3, 21) - 0.5f;
            var fleck = Fbm(u, v * vScale, 90, 90, 1, 22);
            var fine = Fbm(u, v * vScale, 160, 160, 1, 23) - 0.5f;
            float r = 0.80f, g = 0.55f, b = 0.30f;
            var k = 1f + mottle * 0.16f + fine * 0.08f;
            r *= k;
            g *= k * (1f + mottle * 0.05f);
            b *= k;
            var dark = Step(0.72f, 0.82f, fleck);
            var light = 1f - Step(0.16f, 0.26f, fleck);
            r = Lerp(Lerp(r, 0.52f, dark * 0.8f), 0.93f, light * 0.6f);
            g = Lerp(Lerp(g, 0.31f, dark * 0.8f), 0.76f, light * 0.6f);
            b = Lerp(Lerp(b, 0.14f, dark * 0.8f), 0.52f, light * 0.6f);
            return new[] { r, g, b };
        }

        /// <summary>Filter tipping paper (u round, v along the 23 mm): the cork print, mottled and speckled.</summary>
        public static Image Filter() => Make(256, 256, (u, v) => Cork(u, v, 1f));

        /// <summary>The filter's last 4 mm (side, u 0..0.75) and its end face (u 0.75..1, a disc): the tipping paper
        /// darkened where the lips hold it, and the white acetate face with a tan stain in the middle.</summary>
        public static Image FilterEnd() => Make(256, 64, (u, v) =>
        {
            if (u < 0.75f)
            {
                var c = Cork(u / 0.75f, v * 4f / 23f, 1f);
                var wet = (1f - Step(0f, 0.7f, v)) * 0.22f * (0.7f + 0.6f * Fbm(u / 0.75f, v, 12, 3, 2, 31));
                return new[] { c[0] * (1f - wet), c[1] * (1f - wet * 1.1f), c[2] * (1f - wet * 1.2f) };
            }

            var x = (u - 0.875f) / 0.125f;
            var y = (v - 0.5f) / 0.5f;
            var rr = (float)Math.Sqrt(x * x + y * y);
            var fibres = Fbm(u * 4f, v, 40, 40, 2, 32) - 0.5f;
            var l = 0.92f + fibres * 0.08f;
            float r = l, g = l * 0.97f, b = l * 0.9f;
            var stain = (1f - Step(0.1f, 0.55f, rr)) * 0.35f;
            r = Lerp(r, 0.78f, stain);
            g = Lerp(g, 0.62f, stain);
            b = Lerp(b, 0.40f, stain);
            var rim = Step(0.9f, 0.96f, rr);
            var cork = Cork(u, v, 1f);
            return new[] { Lerp(r, cork[0], rim), Lerp(g, cork[1], rim), Lerp(b, cork[2], rim) };
        });

        /// <summary>The scorched band where the paper meets the ash (v 0 paper side .. 1 ash side): white paper going
        /// tan, brown and black along an irregular burn line, with char flecks.</summary>
        public static Image Scorch() => Make(256, 32, (u, v) =>
        {
            var edge = (Fbm(u, 0.3f, 14, 1, 3, 41) - 0.5f) * 0.55f;
            var t = v + edge;
            float r = 0.955f, g = 0.948f, b = 0.925f;
            void Mix(float a0, float a1, float cr, float cg, float cb)
            {
                var w = Step(a0, a1, t);
                r = Lerp(r, cr, w);
                g = Lerp(g, cg, w);
                b = Lerp(b, cb, w);
            }

            Mix(0.12f, 0.28f, 0.84f, 0.72f, 0.50f);
            Mix(0.30f, 0.45f, 0.46f, 0.28f, 0.13f);
            Mix(0.45f, 0.62f, 0.09f, 0.07f, 0.06f);
            var fleck = Fbm(u, v, 80, 10, 1, 42);
            var grey = Step(0.78f, 0.86f, fleck) * Step(0.5f, 0.7f, t);
            return new[] { Lerp(r, 0.42f, grey), Lerp(g, 0.41f, grey), Lerp(b, 0.40f, grey) };
        });

        /// <summary>Ash (u round, v 0 at the burn line .. 1 at the tip), after real cigarette ash (Joel, 2026-11-25:
        /// overhaul): charcoal right at the coal, quickly paling to a light grey that is nearly white at the end; built
        /// up in thin layers (a band per stretch burnt, slightly wavy, some a shade darker); fine dark cracks running
        /// round and along where it has split; a flaky, powdery surface with paler and darker flecks.</summary>
        public static Image Ash() => Make(512, 128, (u, v) =>
        {
            var baseL = Lerp(0.13f, 0.52f, Step(0f, 0.22f, v));
            baseL = Lerp(baseL, 0.80f, Step(0.25f, 0.85f, v));
            // the layers: wavy bands round the ash, each a slightly different grey
            var wave = (Fbm(u, v, 5, 2, 2, 152) - 0.5f) * 0.08f;
            var layer = (float)Math.Floor((v + wave) * 14f);
            var band = (Hash(layer, 151f) - 0.5f) * 0.12f;
            var seam = (float)Math.Exp(-Math.Pow((((v + wave) * 14f) % 1f - 0.5f) / 0.05f, 2));
            // the split lines: thin dark ridges of a noise field, more of them near the coal
            var split = 1f - Math.Abs(Fbm(u, v, 18, 6, 3, 154) - 0.5f) * 2f;
            var cracks = Step(0.9f, 0.97f, split) * (0.5f + 0.5f * (1f - Step(0.2f, 0.7f, v)));
            var powder = Fbm(u, v, 140, 40, 2, 155) - 0.5f;
            var fleck = Fbm(u, v, 200, 60, 1, 156);
            var l = baseL * (1f + band + powder * 0.22f) - seam * 0.06f - cracks * 0.14f;
            l = Lerp(l, Math.Min(1f, l + 0.14f), Step(0.78f, 0.86f, fleck) * Step(0.25f, 0.5f, v));
            l = Lerp(l, l * 0.55f, (1f - Step(0.08f, 0.14f, fleck)) * 0.7f);
            return new[] { l, l * 0.985f, l * 0.965f };
        });

        /// <summary>Where the coal glows through the ash (the emission map, scaled up on a drag): the split lines near
        /// the base glowing orange, the band right at the burn line red-hot, nothing past the first third.</summary>
        public static Image AshGlow() => Make(512, 128, (u, v) =>
        {
            var split = 1f - Math.Abs(Fbm(u, v, 18, 6, 3, 154) - 0.5f) * 2f;
            var lines = Step(0.86f, 0.96f, split);
            var near = 1f - Step(0.0f, 0.32f, v);
            var embers = Step(0.72f, 0.9f, Fbm(u, v, 30, 10, 2, 157)) * (1f - Step(0.05f, 0.25f, v));
            var m = Clamp01(lines * near * 1.1f + near * near * near * 0.55f + embers * 0.6f);
            return new[] { m, m * 0.40f, m * 0.08f };
        });

        private static float Hash(float a, float b)
        {
            var x = (float)Math.Sin(a * 127.1f + b * 311.7f) * 43758.5453f;
            return x - (float)Math.Floor(x);
        }

        private static float EmberHeat(float u, float v)
        {
            // cells of glowing coal between darker crust, hottest in the middle of the ring
            var heat = Fbm(u, v, 16, 4, 3, 61);
            var crust = Step(0.58f, 0.78f, Fbm(u, v, 26, 6, 2, 62));
            var core = Step(0.62f, 0.85f, heat);
            return Clamp01((0.2f + heat * 0.9f + core * 0.5f) * (1f - crust * 0.75f)) * (0.4f + 0.6f * (float)Math.Sin(v * Math.PI));
        }

        /// <summary>The burning ring at the coal, unlit by itself: charcoal crust, dull red where it is hottest. The
        /// glow is EmberGlow (the emission map), which the burn scales up and warms toward yellow on a drag.</summary>
        public static Image Ember() => Make(256, 64, (u, v) =>
        {
            var h = EmberHeat(u, v);
            return new[] { 0.09f + h * 0.28f, 0.06f + h * 0.07f, 0.05f + h * 0.02f };
        });

        /// <summary>The coal's glow: orange cells, their hottest cores toward yellow (so a strong drag reads as the coal
        /// flaring, not just a brighter red).</summary>
        public static Image EmberGlow() => Make(256, 64, (u, v) =>
        {
            var h = EmberHeat(u, v);
            var hot = Step(0.65f, 1f, h);
            return new[] { h, h * (0.36f + 0.34f * hot), h * (0.07f + 0.12f * hot) };
        });

        /// <summary>Cut tobacco seen in the open end of an unlit cigarette.</summary>
        public static Image Tobacco() => Make(64, 64, (u, v) =>
        {
            var strands = Fbm(u + Fbm(u, v, 5, 5, 2, 71, false) * 0.3f, v, 30, 6, 2, 72, false);
            var fleck = Fbm(u, v, 40, 40, 1, 73, false);
            var l = 0.75f + (strands - 0.5f) * 0.6f - Step(0.75f, 0.85f, fleck) * 0.3f;
            return new[] { 0.46f * l, 0.30f * l, 0.15f * l };
        });

        /// <summary>Soft wispy smoke: thin wavy filaments (contour lines of a noise field) over a faint haze, fading
        /// out toward the edge, no hard disc. White; the alpha is the shape.</summary>
        public static Image Smoke() => Make(128, 128, (u, v) =>
        {
            var x = u * 2f - 1f;
            var y = v * 2f - 1f;
            var r = (float)Math.Sqrt(x * x + y * y);
            var fall = 1f - Step(0.35f, 1f, r);
            var n = Fbm(u, v, 3, 3, 4, 81, false);
            var filament = (float)Math.Exp(-Math.Pow((n - 0.5f) / 0.07f, 2));
            var n2 = Fbm(u, v, 5, 5, 3, 82, false);
            var filament2 = (float)Math.Exp(-Math.Pow((n2 - 0.45f) / 0.09f, 2)) * 0.6f;
            var haze = 0.34f * (0.55f + 0.9f * Fbm(u, v, 4, 4, 2, 83, false));
            return new[] { 1f, 1f, 1f, Clamp01((filament + filament2) * 0.5f + haze) * fall * fall };
        });

        /// <summary>The tip smoke's thread (a particle ribbon: u along the ribbon, v across it): a soft strand with a
        /// brighter core and a faint second filament beside it, uniform along u so the ribbon never crawls as it grows.</summary>
        public static Image SmokeRibbon() => Make(16, 64, (u, v) =>
        {
            var x = (v - 0.5f) * 2f;
            var core = (float)Math.Exp(-Math.Pow(x / 0.32f, 2));
            var side = (float)Math.Exp(-Math.Pow((x - 0.45f) / 0.16f, 2)) * 0.35f;
            var halo = (float)Math.Exp(-Math.Pow(x / 0.7f, 2)) * 0.25f;
            // shaded across like a soft round strand (one edge catching the light, the other in its own shadow), so it
            // reads as a filament with thickness rather than a flat strip
            var shade = 0.72f + 0.28f * Step(-0.9f, 0.6f, -x);
            return new[] { shade, shade, shade, Clamp01(core * 0.8f + side + halo) };
        });

        /// <summary>An exhaled puff: a soft billow with lumpy, uneven density inside and ragged, wispy edges (no hard
        /// disc, no bright centre), so overlapping puffs read as one cloud with depth rather than stacked discs.</summary>
        public static Image Puff() => Make(128, 128, (u, v) =>
        {
            var x = u * 2f - 1f;
            var y = v * 2f - 1f;
            var r = (float)Math.Sqrt(x * x + y * y);
            var warp = Fbm(u, v, 3, 3, 3, 91, false) - 0.5f;
            var edge = 1f - Step(0.45f + warp * 0.35f, 1f, r);
            var billow = Fbm(u + warp * 0.2f, v - warp * 0.2f, 4, 4, 4, 92, false);
            var lumps = Step(0.3f, 0.8f, billow);
            // wisps just outside the billow, gone well before the quad's edge (no square corners)
            var strands = (float)Math.Exp(-Math.Pow((Fbm(u, v, 6, 6, 3, 93, false) - 0.5f) / 0.06f, 2)) * (1f - edge) * 0.35f;
            var a = Clamp01(edge * edge * (0.35f + 0.65f * lumps) + strands * Step(0.3f, 0.6f, r) * (1f - Step(0.62f, 0.92f, r)));
            return new[] { 1f, 1f, 1f, a };
        });

        public const int PuffTiles = 2;          // the exhale's puff sheet: PuffTiles x PuffTiles different puffs

        /// <summary>One exhaled billow's density (0..1) at u, v in its own tile; seed picks the shape. Three
        /// overlapping lobes of different sizes (a cauliflower outline, not a disc), lumpy inside, a ragged edge with
        /// a few faint curls, nothing near the tile's border. (One round lobe with hair-thin edge strands read as four
        /// fur balls.)</summary>
        private static float PuffDensity(float u, float v, int seed)
        {
            var x = u * 2f - 1f;
            var y = v * 2f - 1f;
            var warp = Fbm(u, v, 3, 3, 3, 91 + seed * 11, false) - 0.5f;
            var r = 9f;
            for (var l = 0; l < 3; l++)
            {
                var a = 6.2832f * (Hash(seed, l, 401) + l / 3f);
                var off = l == 0 ? 0.08f : 0.18f + 0.14f * Hash(seed, l, 402);
                var rad = l == 0 ? 0.62f : 0.36f + 0.16f * Hash(seed, l, 403);
                var dx = x - off * (float)Math.Cos(a);
                var dy = y - off * (float)Math.Sin(a) * 0.85f;
                r = Math.Min(r, (float)Math.Sqrt(dx * dx + dy * dy) / rad * 0.62f);
            }

            var edge = 1f - Step(0.36f + warp * 0.45f, 0.86f, r);
            var billow = Fbm(u + warp * 0.2f, v - warp * 0.2f, 4, 4, 4, 92 + seed * 11, false);
            var lumps = Step(0.3f, 0.8f, billow);
            var curls = (float)Math.Exp(-Math.Pow((Fbm(u, v, 4, 4, 2, 93 + seed * 11, false) - 0.5f) / 0.05f, 2)) * (1f - edge) * 0.18f;
            return Clamp01(edge * edge * (0.3f + 0.7f * lumps) + curls * Step(0.3f, 0.55f, r) * (1f - Step(0.6f, 0.82f, r)));
        }

        /// <summary>The exhale's puffs (Joel, 2026-11-25: soft 3D wisps, not flat cards): PuffTiles x PuffTiles
        /// different billows on one sheet (a particle picks one), each shaded as a lit volume: light from above (+v;
        /// texture rows run bottom up in Unity), so a billow's top is bright and its thick underside sits in its own
        /// shadow (the density above each texel, marched up, dims it), with a faint bright rim where the edge thins.
        /// Colour carries the shading, alpha the density.</summary>
        public static Image PuffSheet() => Make(128 * PuffTiles, 128 * PuffTiles, (su, sv) =>
        {
            var tx = Math.Min((int)(su * PuffTiles), PuffTiles - 1);
            var ty = Math.Min((int)(sv * PuffTiles), PuffTiles - 1);
            var seed = tx + ty * PuffTiles;
            var u = su * PuffTiles - tx;
            var v = sv * PuffTiles - ty;
            var d = PuffDensity(u, v, seed);
            if (d <= 0.002f)
            {
                return new[] { 1f, 1f, 1f, 0f };
            }

            // optical depth toward the light: density marched up (and a touch toward the left)
            var od = 0f;
            for (var k = 1; k <= 7; k++)
            {
                od += PuffDensity(u - k * 0.012f, v + k * 0.045f, seed);
            }

            var lit = (float)Math.Exp(-od * 0.75f);
            var rim = (1f - d) * 0.12f;                         // thin edges let light through
            var shade = Clamp01(0.42f + 0.62f * lit + rim);
            return new[] { shade, shade, shade, d };
        });

        /// <summary>A lighter flame (u across, v up from the nozzle): blue at the root, a bright yellow-white core, an
        /// orange body tapering to a soft tip. Colour premultiplied toward black at the edges, for additive or alpha.</summary>
        /// <summary>The flame ribbon's opacity (FlameFx: its colours come from the vertex colours): a soft falloff
        /// across (u), so the ribbon's edges never show; a soft start at the root and a soft fade at the tip (v); faint
        /// streaks running up it. White, premultiplied.</summary>
        public static Image Flame() => Make(64, 128, (u, v) =>
        {
            var x = (u * 2f - 1f) * 1.08f;
            var across = Clamp01(1f - x * x);
            across = across * across * (3f - 2f * across);
            var root = Step(0f, 0.12f, v);
            var tip = 1f - Step(0.82f, 1f, v);
            var streak = 0.88f + 0.12f * Fbm(u * 3f, v * 0.6f, 32, 3, 2, 17);
            var a = Clamp01(across * root * tip * streak);
            return new[] { a, a, a, a };
        });

        public static Image Spark() => Make(16, 16, (u, v) =>
        {
            var x = u * 2f - 1f;
            var y = v * 2f - 1f;
            var a = Clamp01(1f - (float)Math.Sqrt(x * x + y * y));
            a *= a;
            return new[] { a, a * 0.85f, a * 0.5f, a };
        });

        /// <summary>Chrome hood: brushed metal with rows of round vent holes on its faces.</summary>
        public static Image Hood() => Make(128, 64, (u, v) =>
        {
            var brushed = 0.78f + (Fbm(u, v, 128, 4, 2, 91) - 0.5f) * 0.12f;
            var cu = (u * 16f) % 1f - 0.5f;
            var cv = (v * 5f) % 1f - 0.5f;
            var hole = 1f - Step(0.22f, 0.3f, (float)Math.Sqrt(cu * cu + cv * cv * 1.6f));
            var rows = Step(0.15f, 0.2f, v) * (1f - Step(0.8f, 0.85f, v));
            var l = Lerp(brushed, 0.05f, hole * rows);
            return new[] { l, l, l * 1.02f };
        });

        /// <summary>The knurled spark wheel (u round).</summary>
        public static Image Wheel() => Make(64, 16, (u, v) =>
        {
            var k = (float)Math.Abs(Math.Sin(u * Math.PI * 28));
            var l = 0.35f + 0.45f * k;
            return new[] { l, l, l };
        });

        /// <summary>Lighter plastic: a faint moulding texture (the colour comes from the material).</summary>
        public static Image Plastic() => Make(64, 64, (u, v) =>
        {
            var l = 0.94f + (Fbm(u, v, 8, 8, 3, 95) - 0.5f) * 0.1f;
            return new[] { l, l, l };
        });

        // --- meshes -------------------------------------------------------------------------------------------

        public sealed class Mesh
        {
            public readonly List<float> Vertices = new List<float>();
            public readonly List<float> Normals = new List<float>();
            public readonly List<float> Uvs = new List<float>();
            public readonly List<List<int>> Submeshes = new List<List<int>> { new List<int>() };
            public int Submesh;

            public int Count => Vertices.Count / 3;

            public int Add(V3 p, V3 n, float u, float v)
            {
                Vertices.Add(p.X);
                Vertices.Add(p.Y);
                Vertices.Add(p.Z);
                var l = n.Length;
                Normals.Add(n.X / l);
                Normals.Add(n.Y / l);
                Normals.Add(n.Z / l);
                Uvs.Add(u);
                Uvs.Add(v);
                return Count - 1;
            }

            public V3 At(int i) => new V3(Vertices[i * 3], Vertices[i * 3 + 1], Vertices[i * 3 + 2]);

            public V3 NormalAt(int i) => new V3(Normals[i * 3], Normals[i * 3 + 1], Normals[i * 3 + 2]);

            /// <summary>A triangle facing `outward` (wound so cross(b - a, c - a) points along it).</summary>
            public void Tri(int a, int b, int c, V3 outward)
            {
                var n = V3.Cross(At(b) - At(a), At(c) - At(a));
                var list = Submeshes[Submesh];
                if (V3.Dot(n, outward) >= 0f)
                {
                    list.Add(a);
                    list.Add(b);
                    list.Add(c);
                }
                else
                {
                    list.Add(a);
                    list.Add(c);
                    list.Add(b);
                }
            }

            public void Quad(int a, int b, int c, int d, V3 outward)
            {
                Tri(a, b, c, outward);
                Tri(a, c, d, outward);
            }

            /// <summary>Quad facing the average of its vertex normals.</summary>
            public void Quad(int a, int b, int c, int d) => Quad(a, b, c, d, NormalAt(a) + NormalAt(b) + NormalAt(c) + NormalAt(d));

            public void NextSubmesh()
            {
                Submeshes.Add(new List<int>());
                Submesh = Submeshes.Count - 1;
            }
        }

        public struct V3
        {
            public float X, Y, Z;

            public V3(float x, float y, float z)
            {
                X = x;
                Y = y;
                Z = z;
            }

            public float Length => (float)Math.Sqrt(X * X + Y * Y + Z * Z) + 1e-12f;
            public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
            public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
            public static V3 operator *(V3 a, float s) => new V3(a.X * s, a.Y * s, a.Z * s);
            public static float Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
            public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);
        }

        private const int Sides = 40;

        /// <summary>Open or capped tube along z from z0 to z1 (metres), radius r(angle 0..1, along 0..1), u round
        /// (u0..u1 of the texture), v along. Caps get planar UVs in `capUv` (u0, v0, size) or the tube's colour.</summary>
        public static void Tube(Mesh m, float z0, float z1, Func<float, float, float> radius, int rings, bool cap0, bool cap1,
                                float u0 = 0f, float u1 = 1f, float[] capUv = null)
        {
            var grid = new int[rings + 1, Sides + 1];
            for (var i = 0; i <= rings; i++)
            {
                var t = i / (float)rings;
                var z = Lerp(z0, z1, t);
                for (var j = 0; j <= Sides; j++)
                {
                    var a = j / (float)Sides;
                    var ang = a * 2 * Math.PI;
                    var r = radius(a % 1f, t);
                    var p = new V3((float)Math.Cos(ang) * r, (float)Math.Sin(ang) * r, z);
                    // normal: radial, tilted by the radius change along the tube
                    var dr = (radius(a % 1f, Math.Min(1f, t + 0.02f)) - radius(a % 1f, Math.Max(0f, t - 0.02f))) / (0.04f * (z1 - z0) + 1e-9f);
                    var n = new V3((float)Math.Cos(ang), (float)Math.Sin(ang), -dr);
                    grid[i, j] = m.Add(p, n, Lerp(u0, u1, a), t);
                }
            }

            for (var i = 0; i < rings; i++)
            {
                for (var j = 0; j < Sides; j++)
                {
                    m.Quad(grid[i, j], grid[i, j + 1], grid[i + 1, j + 1], grid[i + 1, j]);
                }
            }

            for (var e = 0; e < 2; e++)
            {
                if (e == 0 ? !cap0 : !cap1)
                {
                    continue;
                }

                var z = e == 0 ? z0 : z1;
                var t = e == 0 ? 0f : 1f;
                var n = new V3(0f, 0f, e == 0 ? -Math.Sign(z1 - z0) : Math.Sign(z1 - z0));
                float Cu(float x) => capUv != null ? capUv[0] + (x * 0.5f + 0.5f) * capUv[2] : 0.5f * (u0 + u1);
                float Cv(float y) => capUv != null ? capUv[1] + (y * 0.5f + 0.5f) * (capUv.Length > 3 ? capUv[3] : capUv[2]) : t;
                var c = m.Add(new V3(0f, 0f, z), n, Cu(0f), Cv(0f));
                var rim = new int[Sides + 1];
                for (var j = 0; j <= Sides; j++)
                {
                    var a = j / (float)Sides;
                    var ang = a * 2 * Math.PI;
                    var r = radius(a % 1f, t);
                    rim[j] = m.Add(new V3((float)Math.Cos(ang) * r, (float)Math.Sin(ang) * r, z), n,
                        Cu((float)Math.Cos(ang)), Cv((float)Math.Sin(ang)));
                }

                for (var j = 0; j < Sides; j++)
                {
                    m.Tri(c, rim[j], rim[j + 1], n);
                }
            }
        }

        public static Mesh Cylinder(float radius, float length, bool cap0 = false, bool cap1 = false, float[] capUv = null, float u1 = 1f)
        {
            var m = new Mesh();
            Tube(m, -length / 2f, length / 2f, (a, t) => radius, 1, cap0, cap1, 0f, u1, capUv);
            return m;
        }

        public const int AshVariants = 4;
        // per ash variant: lump amplitude, taper toward the tip, slant of the broken end (m across the radius), its seed
        private static readonly float[] AshLump = { 1f, 1.35f, 0.75f, 1.15f };
        private static readonly float[] AshTaper = { 0.05f, 0.09f, 0.03f, 0.07f };
        private static readonly float[] AshSlant = { 0f, 0.00032f, 0.00016f, 0.00048f };

        /// <summary>The ash: a crumbly column a little narrower than the paper, lumpy and wrinkled along its length,
        /// the tip end domed and broken, not a flat cap. 2.8 mm long (centred), stretched along z as it builds.
        /// `variant` (0..AshVariants-1) changes the lumps, the taper and how slanted the broken end is, so each
        /// cigarette's ash (and each new ash after a tap) has its own silhouette.</summary>
        public static Mesh AshColumn(int variant = 0)
        {
            const float length = 0.0028f;
            var v = ((variant % AshVariants) + AshVariants) % AshVariants;
            var seed = 101 + v * 13;
            var lumpAmp = AshLump[v];
            var taperAmp = AshTaper[v];
            var slant = AshSlant[v];
            var slantAt = v * 1.7f;
            var m = new Mesh();
            float R(float a, float t)
            {
                var lump = Fbm(a, t, 9, 2, 3, seed) - 0.5f;
                var wrinkle = Fbm(a, t, 24, 1, 2, seed + 1) - 0.5f;
                var taper = 1f - taperAmp * t;
                return (0.00392f + lump * 0.00045f * lumpAmp + wrinkle * 0.0002f) * taper;
            }

            Tube(m, -length / 2f, length / 2f, R, 6, false, false);
            // the broken dome at the tip: rings shrinking to the centre, pushed out and roughened
            const int domeRings = 5;
            var prev = new int[Sides + 1];
            var edge = new int[Sides + 1];
            for (var j = 0; j <= Sides; j++)
            {
                var a = j / (float)Sides;
                var ang = a * 2 * Math.PI;
                var r = R(a % 1f, 1f);
                edge[j] = m.Add(new V3((float)Math.Cos(ang) * r, (float)Math.Sin(ang) * r, length / 2f),
                    new V3((float)Math.Cos(ang), (float)Math.Sin(ang), 0.6f), a, 1f);
            }

            Array.Copy(edge, prev, edge.Length);
            for (var k = 1; k <= domeRings; k++)
            {
                var f = 1f - k / (float)domeRings;
                var ring = new int[Sides + 1];
                for (var j = 0; j <= Sides; j++)
                {
                    var a = j / (float)Sides;
                    var ang = a * 2 * Math.PI;
                    var rough = (Fbm(a, f, 10, 4, 2, seed + 2) - 0.5f) * 0.0005f * lumpAmp;
                    var r = R(a % 1f, 1f) * f;
                    // the broken end leans: higher on one side (the lean fades toward the dome's middle)
                    var lean = slant * (float)Math.Cos(ang - slantAt) * f;
                    var z = length / 2f + 0.00035f * (float)Math.Sqrt(1f - f * f) + rough + lean;
                    var n = new V3((float)Math.Cos(ang) * f, (float)Math.Sin(ang) * f, 1.2f - f * 0.6f);
                    ring[j] = m.Add(new V3((float)Math.Cos(ang) * r, (float)Math.Sin(ang) * r, z), n, a, 1f - f * 0.25f);
                }

                for (var j = 0; j < Sides; j++)
                {
                    m.Quad(prev[j], prev[j + 1], ring[j + 1], ring[j], new V3(0f, 0f, 1f));
                }

                prev = ring;
            }

            return m;
        }

        /// <summary>The coal: a ring just proud of the paper and ash where they meet, 1.4 mm wide.</summary>
        public static Mesh EmberRing()
        {
            var m = new Mesh();
            Tube(m, -0.0007f, 0.0007f, (a, t) => 0.00398f + (Fbm(a, t, 10, 1, 2, 111) - 0.5f) * 0.00012f, 2, false, false);
            return m;
        }

        /// <summary>A disc at z = 0 facing +z (the open end of the paper: cut tobacco).</summary>
        public static Mesh Disc(float radius)
        {
            var m = new Mesh();
            Tube(m, -0.0001f, 0f, (a, t) => radius, 1, false, true, 0f, 1f, new[] { 0f, 0f, 1f });
            return m;
        }

        // --- the lighter (Crickent model units, metres; the top is -z, the flame at (7.5, 0, -56.6) mm) -------

        /// <summary>Rounded-rectangle prism from z0 to z1: x in [x0, x1], y in [-hy, hy], corner radius r. Bottom edge
        /// (z1 side) bevelled by `bevel`. UV u round the profile, v along z scaled by vScale.</summary>
        private static void RoundBox(Mesh m, float x0, float x1, float hy, float r, float z0, float z1, float bevel0, float bevel1,
                                     bool cap0, bool cap1, float vScale = 1f)
        {
            const int arc = 7;
            var profile = new List<(float X, float Y, float Nx, float Ny)>();
            var centers = new[] { (x1 - r, hy - r, 0.0), (x0 + r, hy - r, 0.5 * Math.PI), (x0 + r, -hy + r, Math.PI), (x1 - r, -hy + r, 1.5 * Math.PI) };
            foreach (var (cx, cy, start) in centers)
            {
                for (var k = 0; k <= arc; k++)
                {
                    var ang = start + k / (double)arc * 0.5 * Math.PI;
                    profile.Add(((float)(cx + Math.Cos(ang) * r), (float)(cy + Math.Sin(ang) * r), (float)Math.Cos(ang), (float)Math.Sin(ang)));
                }
            }

            profile.Add(profile[0]);
            var perimeter = 0f;
            var us = new float[profile.Count];
            for (var i = 1; i < profile.Count; i++)
            {
                perimeter += (float)Math.Sqrt(Math.Pow(profile[i].X - profile[i - 1].X, 2) + Math.Pow(profile[i].Y - profile[i - 1].Y, 2));
                us[i] = perimeter;
            }

            var dz = Math.Sign(z1 - z0);
            // rings: (z, inset, normal tilt along z)
            var rings = new List<(float Z, float Inset, float Tilt)>();
            if (bevel0 > 0f)
            {
                rings.Add((z0, bevel0, -dz * 0.8f));
                rings.Add((z0 + dz * bevel0 * 0.3f, bevel0 * 0.3f, -dz * 0.35f));
            }

            rings.Add((z0 + dz * bevel0, 0f, 0f));
            rings.Add((z1 - dz * bevel1, 0f, 0f));
            if (bevel1 > 0f)
            {
                rings.Add((z1 - dz * bevel1 * 0.3f, bevel1 * 0.3f, dz * 0.35f));
                rings.Add((z1, bevel1, dz * 0.8f));
            }

            var grid = new int[rings.Count, profile.Count];
            for (var i = 0; i < rings.Count; i++)
            {
                for (var j = 0; j < profile.Count; j++)
                {
                    var p = profile[j];
                    var (z, inset, tilt) = rings[i];
                    grid[i, j] = m.Add(new V3(p.X - p.Nx * inset, p.Y - p.Ny * inset, z), new V3(p.Nx, p.Ny, tilt),
                        us[j] / perimeter, Math.Abs(z - z0) * vScale);
                }
            }

            for (var i = 0; i + 1 < rings.Count; i++)
            {
                for (var j = 0; j + 1 < profile.Count; j++)
                {
                    m.Quad(grid[i, j], grid[i, j + 1], grid[i + 1, j + 1], grid[i + 1, j]);
                }
            }

            for (var e = 0; e < 2; e++)
            {
                if (e == 0 ? !cap0 : !cap1)
                {
                    continue;
                }

                var ri = e == 0 ? 0 : rings.Count - 1;
                var n = new V3(0f, 0f, e == 0 ? -dz : dz);
                var (z, inset, _) = rings[ri];
                var c = m.Add(new V3((x0 + x1) / 2f, 0f, z), n, 0.5f, 0.5f);
                var rim = new int[profile.Count];
                for (var j = 0; j < profile.Count; j++)
                {
                    var p = profile[j];
                    rim[j] = m.Add(new V3(p.X - p.Nx * inset, p.Y - p.Ny * inset, z), n,
                        0.5f + (p.X - (x0 + x1) / 2f) / (x1 - x0) * 0.5f, 0.5f + p.Y / (2f * hy) * 0.5f);
                }

                for (var j = 0; j + 1 < profile.Count; j++)
                {
                    m.Tri(c, rim[j], rim[j + 1], n);
                }
            }
        }

        private const float Mm = 0.001f;

        /// <summary>The lighter body: submesh 0 plastic body, 1 chrome hood + nozzle + wheel fork, 2 the gas lever. Same
        /// bounds and layout as the game's Crickent model (28.6 x 14.7 x 112.7 mm before the 0.75 hand scale) so
        /// the fitted grip and the thumb on the wheel still match.</summary>
        public static Mesh LighterBody()
        {
            var m = new Mesh();
            RoundBox(m, -14.3f * Mm, 14.3f * Mm, 7.35f * Mm, 5.5f * Mm, -44f * Mm, 56.4f * Mm, 0f, 1.6f * Mm, true, true, 4f);
            m.NextSubmesh();
            RoundBox(m, 3.2f * Mm, 14.0f * Mm, 6.9f * Mm, 2.2f * Mm, -43.5f * Mm, -55.4f * Mm, 0f, 1.0f * Mm, false, true, 1f / (11.9f * Mm));
            var from = m.Count;
            Tube(m, -55.0f * Mm, -56.35f * Mm, (a, t) => 1.25f * Mm, 1, false, true);
            Shift(m, from, 7.5f * Mm, 0f);
            foreach (var side in new[] { -1f, 1f })
            {
                from = m.Count;
                RoundBox(m, -6.6f * Mm, 3.4f * Mm, 0.5f * Mm, 0.45f * Mm, -43.8f * Mm, -51.6f * Mm, 0f, 0.4f * Mm, false, true);
                Shift(m, from, 0f, side * 4.95f * Mm);
            }

            m.NextSubmesh();
            RoundBox(m, -14.0f * Mm, -5.8f * Mm, 5.6f * Mm, 1.3f * Mm, -43.5f * Mm, -47.6f * Mm, 0f, 0.6f * Mm, false, true);
            return m;
        }

        /// <summary>Moves the vertices added since index `from` (a part built centred at the origin) by (dx, dy).</summary>
        private static void Shift(Mesh m, int from, float dx, float dy)
        {
            for (var i = from; i < m.Count; i++)
            {
                m.Vertices[i * 3] += dx;
                m.Vertices[i * 3 + 1] += dy;
            }
        }

        /// <summary>The spark wheel at the origin, its axle along y (radius 5 mm, 8.4 mm wide), knurled.</summary>
        public static Mesh LighterWheel()
        {
            var m = new Mesh();
            Tube(m, -4.2f * Mm, 4.2f * Mm, (a, t) => 5.0f * Mm, 1, true, true, 0f, 1f, new[] { 0f, 0f, 0.1f });
            for (var i = 0; i < m.Count; i++)
            {
                // tube along z -> along y
                var y = m.Vertices[i * 3 + 2];
                var z = m.Vertices[i * 3 + 1];
                m.Vertices[i * 3 + 1] = y;
                m.Vertices[i * 3 + 2] = z;
                var ny = m.Normals[i * 3 + 2];
                var nz = m.Normals[i * 3 + 1];
                m.Normals[i * 3 + 1] = ny;
                m.Normals[i * 3 + 2] = nz;
            }

            // swapping y and z mirrors the mesh: flip every triangle back to face out
            foreach (var list in m.Submeshes)
            {
                for (var k = 0; k < list.Count; k += 3)
                {
                    var t = list[k + 1];
                    list[k + 1] = list[k + 2];
                    list[k + 2] = t;
                }
            }

            return m;
        }

        public static readonly float[] WheelCentre = { -1.1f * Mm, 0f, -51.3f * Mm };

        /// <summary>A flame card: a quad 1 wide, `height` tall from the nozzle up along +z (the Flame object's axis),
        /// in the x-z plane; FlameFx turns it about z to face the camera.</summary>
        public static Mesh FlameCard(float width, float height)
        {
            var m = new Mesh();
            var n = new V3(0f, -1f, 0f);
            var a = m.Add(new V3(-width / 2f, 0f, -height * 0.06f), n, 0f, 0f);
            var b = m.Add(new V3(width / 2f, 0f, -height * 0.06f), n, 1f, 0f);
            var c = m.Add(new V3(width / 2f, 0f, height * 0.94f), n, 1f, 1f);
            var d = m.Add(new V3(-width / 2f, 0f, height * 0.94f), n, 0f, 1f);
            m.Quad(a, b, c, d, n);
            return m;
        }
    }
}
