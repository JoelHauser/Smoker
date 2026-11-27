using System;
using System.Collections.Generic;

namespace Smoker.Client
{
    /// <summary>The cigarette brands Smoker dresses (from the pack's template id; Generic for any other pack).</summary>
    internal enum Brand { Generic, Apollo, Malboro, Wilston, Strike }

    /// <summary>What lights the cigarette (from the ignition item Smoker picks in the inventory).</summary>
    internal enum Tool { Disposable, Zibbo, GoldZibbo, SurvL, Matches, HuntingMatches }

    /// <summary>Where the ignition tools' parts and flames are, in each tool's own frame (metres; the top is -z, as in
    /// the Crickent model the disposable lighter keeps; x across the wide side, y through the thin side). Shared by the
    /// meshes below, the game (part pivots, flame points) and tools/clips (grips, timelines), which reads them from the
    /// tools.json that tools/art writes.</summary>
    internal static class ToolGeometry
    {
        // --- Zibbo: a flip-top petrol lighter (the game's model: case ~38 x 13 x 39 mm, lid ~18 mm, side hinge) ---------
        public const float ZibboHalfX = 0.019f, ZibboHalfY = 0.0068f;
        public const float ZibboCaseTop = -0.008f, ZibboCaseBottom = 0.031f, ZibboLidTop = -0.026f;
        public static readonly float[] ZibboHinge = { 0.019f, 0f, -0.008f };      // the lid turns about +y here
        public const float ZibboLidOpen = -122f;                                   // degrees about +y: up and over to +x
        public static readonly float[] ZibboWheel = { -0.0080f, 0f, -0.0205f };   // axle along y
        public const float ZibboWheelRadius = 0.0042f;
        public static readonly float[] ZibboWick = { 0.0025f, 0f, -0.0215f };     // the flame's root

        // --- SurvL: a cylindrical windproof lighter, screw cap (the game's model: 28 mm across, ~75 mm with the cap) ---
        public const float SurvRadius = 0.014f, SurvBodyTop = -0.010f, SurvBodyBottom = 0.034f;
        public const float SurvBandTop = -0.0145f, SurvInsertRadius = 0.0088f, SurvInsertTop = -0.0275f;
        public const float SurvCapRadius = 0.0149f, SurvCapLength = 0.021f;      // cap bottom sits at SurvBodyTop
        public static readonly float[] SurvWheel = { -0.0052f, 0f, -0.0245f };
        public const float SurvWheelRadius = 0.0034f;
        public static readonly float[] SurvWick = { 0.0028f, 0f, -0.0255f };

        // --- matchbox (classic matches): sleeve 52 x 15 x 35 mm, the tray slides out along +x; strikers on the +-z sides
        public const float BoxHalfX = 0.026f, BoxHalfY = 0.0075f, BoxHalfZ = 0.0175f;
        public const float TrayOpen = 0.022f;
        public const float MatchLength = 0.044f, MatchHalfWidth = 0.001f;
        public const float MatchHeadLength = 0.0042f, MatchHeadRadius = 0.0019f;

        // --- hunting matches: a blister card 92 x 74 x 6 mm; storm matches 60 mm, a 22 mm coated head; striker on -z --
        public const float CardHalfX = 0.046f, CardHalfY = 0.003f, CardHalfZ = 0.037f;
        public const float HuntLength = 0.060f, HuntHalfWidth = 0.0013f, HuntCoatLength = 0.022f, HuntCoatRadius = 0.0024f;
        public const int CardMatches = 7;
    }

    internal static partial class CigaretteArt
    {
        // --- brand textures (from each pack's own art: colours and marks, not reproductions of real cigarettes) ------

        /// <summary>Tipping paper (u round, v along the filter, v = 1 at the band): cork for Malboro and the fallback;
        /// white for Apollo and Wilston (Wilston "LIGHTS": a ring of ventilation holes); for Strike there is no filter,
        /// the paper runs to the mouth end. A small pack-coloured mark on one side near the band.</summary>
        public static Image FilterFor(Brand brand) => Make(256, 256, (u, v) =>
        {
            float[] c;
            switch (brand)
            {
                case Brand.Apollo:
                case Brand.Wilston:
                    c = WhiteTipping(u, v);
                    break;
                case Brand.Strike:
                    c = PaperAt(u, v * 0.47f);
                    break;
                default:
                    c = Cork(u, v, 1f);
                    break;
            }

            Ring(c, v, brand);
            Mark(c, u, v, brand);
            return c;
        });

        /// <summary>The filter's last 4 mm and end face (as FilterEnd); Strike: paper and a cut-tobacco end.</summary>
        public static Image FilterEndFor(Brand brand) => Make(256, 64, (u, v) =>
        {
            if (brand == Brand.Generic || brand == Brand.Malboro)
            {
                return FilterEndPixel(u, v);
            }

            if (u < 0.75f)
            {
                var c = brand == Brand.Strike ? PaperAt(u / 0.75f, v * 0.08f) : WhiteTipping(u / 0.75f, v * 4f / 23f);
                var wet = (1f - Step(0f, 0.7f, v)) * 0.12f;
                return new[] { c[0] * (1f - wet), c[1] * (1f - wet * 1.05f), c[2] * (1f - wet * 1.1f) };
            }

            var x = (u - 0.875f) / 0.125f;
            var y = (v - 0.5f) / 0.5f;
            var rr = (float)Math.Sqrt(x * x + y * y);
            if (brand == Brand.Strike)
            {
                // the open mouth end of an unfiltered cigarette: cut tobacco in a paper rim
                var strands = Fbm(u * 4f + Fbm(u, v, 5, 5, 2, 71, false) * 0.3f, v, 30, 6, 2, 72, false);
                var l = 0.75f + (strands - 0.5f) * 0.6f;
                var rim = Step(0.9f, 0.96f, rr);
                return new[] { Lerp(0.46f * l, 0.95f, rim), Lerp(0.30f * l, 0.94f, rim), Lerp(0.15f * l, 0.9f, rim) };
            }

            var fibres = Fbm(u * 4f, v, 40, 40, 2, 32) - 0.5f;
            var w = 0.93f + fibres * 0.07f;
            var stain = (1f - Step(0.1f, 0.55f, rr)) * 0.3f;
            var ring = Step(0.9f, 0.96f, rr);
            var t = WhiteTipping(u, v);
            return new[] { Lerp(Lerp(w, 0.8f, stain), t[0], ring), Lerp(Lerp(w * 0.97f, 0.66f, stain), t[1], ring), Lerp(Lerp(w * 0.92f, 0.45f, stain), t[2], ring) };
        });

        // the paper's size, mm: 49 mm long (v from the tipping joint), 24.5 mm round (r 3.9 mm); the first 17.6 mm never
        // burns (CigaretteBurn.MaxBurn 0.64), so brand print sits in it
        private const float PaperRoundMm = 24.5f, PaperAlongMm = 49f;

        /// <summary>The cigarette paper per brand (u round, v along from the tipping joint): each brand's own paper
        /// tone and fibre and one small print in the part that never burns, in the pack's colours (marks, not anyone's
        /// logo). All of them: a faint shadow under the tipping's lip at the joint. Generic: the plain paper (Paper).
        /// Malboro bright white, a small red chevron; Apollo warm ivory, coarser and matte, the pack's blue globe over a
        /// red bar; Wilston cool white and smooth, a navy double pinstripe all round and a dashed navy word; Strike
        /// cream, a thin red ring all round by the joint.</summary>
        public static Image PaperFor(Brand brand) => Make(256, 512, (u, v) =>
        {
            float baseL, warm, cool, fibreAmp, laidAmp;
            switch (brand)
            {
                case Brand.Malboro: baseL = 0.962f; warm = 0.995f; cool = 0.975f; fibreAmp = 0.026f; laidAmp = 0.005f; break;
                case Brand.Apollo: baseL = 0.935f; warm = 0.982f; cool = 0.925f; fibreAmp = 0.045f; laidAmp = 0.011f; break;
                case Brand.Wilston: baseL = 0.965f; warm = 0.998f; cool = 0.992f; fibreAmp = 0.018f; laidAmp = 0.003f; break;
                case Brand.Strike: baseL = 0.948f; warm = 0.986f; cool = 0.938f; fibreAmp = 0.032f; laidAmp = 0.007f; break;
                default: baseL = 0.955f; warm = 0.993f; cool = 0.968f; fibreAmp = 0.03f; laidAmp = 0.006f; break;
            }

            var grain = Fbm(u, v, 64, 256, 2, 11) - 0.5f;
            var fibre = Fbm(u, v, 96, 12, 2, 12) - 0.5f;
            var laid = (float)Math.Cos(v * 2 * Math.PI * 60) * laidAmp;
            var l = baseL + grain * 0.025f + fibre * fibreAmp + laid;
            var seam = Step(0.0f, 0.004f, u) * (1f - Step(0.028f, 0.034f, u));
            var glue = Math.Max(0f, 1f - Math.Abs(u - 0.031f) / 0.0035f);
            l -= seam * 0.018f + glue * 0.04f;
            var mmV = v * PaperAlongMm;
            l *= 1f - 0.06f * (1f - Step(0f, 0.45f, mmV));          // the tipping's lip shades the paper just past it
            var c = new[] { l, l * warm, l * cool };
            if (brand != Brand.Generic)
            {
                PaperPrint(c, u, mmV, brand);
            }

            return c;
        });

        private static void Ink(float[] c, float k, float r, float g, float b)
        {
            k = Clamp01(k) * 0.92f;                                   // printed ink, not paint: a touch of paper through it
            c[0] = Lerp(c[0], r, k);
            c[1] = Lerp(c[1], g, k);
            c[2] = Lerp(c[2], b, k);
        }

        /// <summary>A soft-edged stroke: 1 inside half-width w of distance d, 0 a pixel (0.1 mm) beyond it.</summary>
        private static float Stroke(float d, float w) => 1f - Step(w, w + 0.1f, d);

        private static void PaperPrint(float[] c, float u, float mmV, Brand brand)
        {
            // the print faces the same way as the tipping's mark (u 0.25); x round the cigarette, mm from there
            var x = (u - 0.25f) * PaperRoundMm;
            switch (brand)
            {
                case Brand.Malboro:
                {
                    // a small red roof (chevron), 3.2 mm wide, 0.35 mm strokes, 3.6 mm past the joint
                    var y = mmV - 3.6f + Math.Abs(x) * 0.55f;
                    Ink(c, Stroke(Math.Abs(y), 0.17f) * Stroke(Math.Abs(x), 1.6f), 0.70f, 0.10f, 0.10f);
                    break;
                }
                case Brand.Apollo:
                {
                    // the pack's blue globe (a ring with a band across) over a short red bar
                    var d = (float)Math.Sqrt(x * x + (mmV - 4.4f) * (mmV - 4.4f));
                    Ink(c, Stroke(Math.Abs(d - 1.0f), 0.14f) + Stroke(Math.Abs(mmV - 4.4f), 0.09f) * Stroke(d, 1.0f), 0.15f, 0.26f, 0.56f);
                    Ink(c, Stroke(Math.Abs(mmV - 2.5f), 0.16f) * Stroke(Math.Abs(x), 1.5f), 0.70f, 0.13f, 0.10f);
                    break;
                }
                case Brand.Wilston:
                {
                    // a navy double pinstripe all round, and a dashed navy word on the mark's side
                    Ink(c, Stroke(Math.Abs(mmV - 1.5f), 0.09f) + Stroke(Math.Abs(mmV - 2.1f), 0.09f), 0.12f, 0.16f, 0.36f);
                    var dash = Step(0.25f, 0.45f, (float)Math.Abs(Math.Sin(x * 3.4f)));
                    Ink(c, Stroke(Math.Abs(mmV - 4.2f), 0.3f) * Stroke(Math.Abs(x), 2.1f) * dash, 0.12f, 0.16f, 0.36f);
                    break;
                }
                case Brand.Strike:
                    // the band is paper white: a thin red ring marks the joint all round
                    Ink(c, Stroke(Math.Abs(mmV - 1.6f), 0.12f), 0.72f, 0.12f, 0.12f);
                    break;
            }
        }

        /// <summary>The cut tobacco in the open end of an unlit cigarette, per brand: Apollo darker and coarser, Strike
        /// a dark toasted red-brown (unfiltered), Wilston a light blend; Malboro and the fallback as Tobacco.</summary>
        public static Image TobaccoFor(Brand brand) => Make(64, 64, (u, v) =>
        {
            float r = 0.46f, g = 0.30f, b = 0.15f, cut = 30f, fleckAt = 0.75f;
            switch (brand)
            {
                case Brand.Apollo: r = 0.38f; g = 0.24f; b = 0.12f; cut = 20f; fleckAt = 0.68f; break;
                case Brand.Strike: r = 0.42f; g = 0.24f; b = 0.12f; cut = 26f; break;
                case Brand.Wilston: r = 0.53f; g = 0.37f; b = 0.20f; cut = 34f; fleckAt = 0.8f; break;
            }

            var strands = Fbm(u + Fbm(u, v, 5, 5, 2, 71, false) * 0.3f, v, cut, 6, 2, 72, false);
            var fleck = Fbm(u, v, 40, 40, 1, 73, false);
            var l = 0.75f + (strands - 0.5f) * 0.6f - Step(fleckAt, fleckAt + 0.1f, fleck) * 0.3f;
            return new[] { r * l, g * l, b * l };
        });

        /// <summary>How smooth the brand's paper is (Standard smoothness): restrained, a cigarette is matte.</summary>
        public static float PaperGloss(Brand brand) => brand switch
        {
            Brand.Apollo => 0.10f,
            Brand.Wilston => 0.16f,
            Brand.Strike => 0.12f,
            _ => 0.14f,
        };

        /// <summary>The band where the tipping meets the paper, as an RGB colour. Strike has no tipping: the band (which
        /// also closes the 1.2 mm between the mouth section and the paper) is paper white there.</summary>
        public static float[] BandColour(Brand brand)
        {
            switch (brand)
            {
                case Brand.Apollo: return new[] { 0.72f, 0.12f, 0.1f };     // the red of "СОЮЗ"
                case Brand.Wilston: return new[] { 0.12f, 0.16f, 0.36f };   // the pack's navy
                case Brand.Strike: return new[] { 0.95f, 0.94f, 0.91f };
                default: return new[] { 0.78f, 0.62f, 0.28f };              // gold, as before
            }
        }

        private static float[] FilterEndPixel(float u, float v)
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
        }

        private static float[] WhiteTipping(float u, float v)
        {
            var grain = Fbm(u, v, 48, 48, 2, 201) - 0.5f;
            var l = 0.93f + grain * 0.03f;
            return new[] { l, l * 0.99f, l * 0.965f };
        }

        private static float[] PaperAt(float u, float v)
        {
            var grain = Fbm(u, v, 64, 256, 2, 11) - 0.5f;
            var fibre = Fbm(u, v, 96, 12, 2, 12) - 0.5f;
            var l = 0.955f + grain * 0.025f + fibre * 0.03f;
            return new[] { l, l * 0.993f, l * 0.968f };
        }

        /// <summary>Printed rings near the band (v close to 1): Malboro a second thin gold line, Apollo red over blue,
        /// Wilston a navy line and the ventilation holes of a "light" cigarette, Strike a red line near the mouth end.</summary>
        private static void Ring(float[] c, float v, Brand brand)
        {
            void Line(float at, float width, float r, float g, float b, float strength = 1f)
            {
                var k = (1f - Step(width * 0.5f, width * 0.5f + 0.006f, Math.Abs(v - at))) * strength;
                c[0] = Lerp(c[0], r, k);
                c[1] = Lerp(c[1], g, k);
                c[2] = Lerp(c[2], b, k);
            }

            switch (brand)
            {
                case Brand.Malboro:
                case Brand.Generic:
                    Line(0.94f, 0.012f, 0.8f, 0.64f, 0.3f, 0.9f);
                    break;
                case Brand.Apollo:
                    Line(0.95f, 0.014f, 0.72f, 0.12f, 0.1f);
                    Line(0.91f, 0.01f, 0.12f, 0.22f, 0.5f);
                    break;
                case Brand.Wilston:
                    Line(0.93f, 0.016f, 0.12f, 0.16f, 0.36f);
                    break;
                case Brand.Strike:
                    Line(0.12f, 0.012f, 0.75f, 0.12f, 0.12f);
                    break;
            }
        }

        private static void Mark(float[] c, float u, float v, Brand brand)
        {
            // one small mark on one side, 2-3 mm, so it reads as print without pretending to be a logo
            // in v units (the filter's 23 mm), so marks keep their shape: u spans the 24.5 mm round (was x3.5, which drew
            // every mark ~3x taller than wide)
            var du = (u - 0.25f) * (PaperRoundMm / 23f);
            switch (brand)
            {
                case Brand.Apollo:
                {
                    // the pack's blue globe: a small blue disc
                    var d = (float)Math.Sqrt(du * du + Math.Pow(v - 0.78f, 2));
                    var k = 1f - Step(0.035f, 0.045f, d);
                    c[0] = Lerp(c[0], 0.16f, k);
                    c[1] = Lerp(c[1], 0.28f, k);
                    c[2] = Lerp(c[2], 0.6f, k);
                    break;
                }
                case Brand.Malboro:
                {
                    // the pack's red chevron: a small red roof shape
                    var k = (1f - Step(0f, 0.01f, Math.Abs(v - 0.8f + Math.Abs(du) * 0.6f) - 0.012f)) * (1f - Step(0.06f, 0.07f, Math.Abs(du)));
                    c[0] = Lerp(c[0], 0.72f, k);
                    c[1] = Lerp(c[1], 0.1f, k);
                    c[2] = Lerp(c[2], 0.1f, k);
                    break;
                }
                case Brand.Wilston:
                {
                    // a navy printed word, as dashes
                    var k = (1f - Step(0f, 0.004f, Math.Abs(v - 0.8f) - 0.008f)) * (1f - Step(0.08f, 0.09f, Math.Abs(du)))
                            * Step(0.35f, 0.55f, (float)Math.Abs(Math.Sin(du * 60f)));
                    c[0] = Lerp(c[0], 0.12f, k);
                    c[1] = Lerp(c[1], 0.16f, k);
                    c[2] = Lerp(c[2], 0.36f, k);
                    break;
                }
                case Brand.Strike:
                {
                    // the pack's red bullseye: a small red ring
                    var d = (float)Math.Sqrt(du * du + Math.Pow(v - 0.25f, 2));
                    var k = (1f - Step(0.006f, 0.01f, Math.Abs(d - 0.04f))) + (1f - Step(0.015f, 0.02f, d));
                    k = Clamp01(k);
                    c[0] = Lerp(c[0], 0.75f, k);
                    c[1] = Lerp(c[1], 0.12f, k);
                    c[2] = Lerp(c[2], 0.12f, k);
                    break;
                }
            }

            if (brand == Brand.Wilston)
            {
                // ventilation holes: a ring of tiny dark perforations 6 mm from the mouth end
                var hole = (float)Math.Abs(Math.Sin(u * Math.PI * 64)) > 0.85f && Math.Abs(v - 0.27f) < 0.006f ? 1f : 0f;
                c[0] = Lerp(c[0], c[0] * 0.75f, hole);
                c[1] = Lerp(c[1], c[1] * 0.75f, hole);
                c[2] = Lerp(c[2], c[2] * 0.75f, hole);
            }
        }

        // --- tool textures (original procedural art) -----------------------------------------------------------

        /// <summary>Brushed metal without vents (the Zibbo lid, chimney edges, the SurvL band and insert).</summary>
        public static Image Brushed() => Make(128, 64, (u, v) =>
        {
            var l = 0.78f + (Fbm(u, v, 2, 90, 2, 301) - 0.5f) * 0.18f;
            return new[] { l, l, l * 1.02f };
        });

        /// <summary>A chimney with rows of round vents (Zibbo and SurvL inserts).</summary>
        public static Image Chimney() => Make(128, 64, (u, v) =>
        {
            var brushed = 0.8f + (Fbm(u, v, 2, 80, 2, 302) - 0.5f) * 0.15f;
            var cu = (u * 12f) % 1f - 0.5f;
            var cv = (v * 3f) % 1f - 0.5f;
            var hole = 1f - Step(0.2f, 0.28f, (float)Math.Sqrt(cu * cu + cv * cv * 1.4f));
            var l = Lerp(brushed, 0.04f, hole * Step(0.15f, 0.2f, v) * (1f - Step(0.8f, 0.85f, v)));
            return new[] { l, l, l * 1.02f };
        });

        /// <summary>The Zibbo's case wrap: a worn brown finish with fine grain (the material tints it; gold for the
        /// golden one).</summary>
        public static Image Case() => Make(128, 128, (u, v) =>
        {
            var grain = Fbm(u, v, 30, 30, 3, 311) - 0.5f;
            var wear = Step(0.62f, 0.8f, Fbm(u, v, 4, 4, 3, 312));
            var l = 0.82f + grain * 0.12f + wear * 0.2f;
            return new[] { l, l, l };
        });

        /// <summary>A matchbox label: a dark red border, a cream panel, a simple dark emblem (an original design).</summary>
        public static Image MatchLabel() => Make(128, 96, (u, v) =>
        {
            var border = Step(0.06f, 0.09f, Math.Min(Math.Min(u, 1f - u), Math.Min(v, 1f - v)) * 1.3f);
            var grain = (Fbm(u, v, 40, 30, 2, 321) - 0.5f) * 0.06f;
            float r = Lerp(0.42f, 0.9f, border) + grain, g = Lerp(0.1f, 0.84f, border) + grain, b = Lerp(0.08f, 0.68f, border) + grain;
            var d = (float)Math.Sqrt(Math.Pow((u - 0.5f) * 1.33f, 2) + Math.Pow(v - 0.5f, 2));
            var emblem = (1f - Step(0.17f, 0.19f, d)) * Step(0.12f, 0.14f, d) + (1f - Step(0.06f, 0.08f, d));
            r = Lerp(r, 0.18f, emblem * border);
            g = Lerp(g, 0.12f, emblem * border);
            b = Lerp(b, 0.1f, emblem * border);
            return new[] { r, g, b };
        });

        /// <summary>The striking surface: dark red-brown, gritty, scuffed where matches have been struck.</summary>
        public static Image Striker() => Make(128, 32, (u, v) =>
        {
            var grit = Fbm(u, v, 80, 20, 2, 331) - 0.5f;
            var scuff = Step(0.55f, 0.8f, Fbm(u, v, 6, 2, 2, 332)) * 0.25f;
            var l = 0.3f + grit * 0.25f + scuff;
            return new[] { l * 1.25f, l * 0.75f, l * 0.6f };
        });

        /// <summary>Plain cardboard (the tray).</summary>
        public static Image Cardboard() => Make(64, 64, (u, v) =>
        {
            var l = 0.8f + (Fbm(u, v, 20, 20, 3, 341) - 0.5f) * 0.1f;
            return new[] { l, l * 0.93f, l * 0.8f };
        });

        /// <summary>The matches lying in the tray seen from above (u along them; the heads at u = 0, inside, the tails
        /// toward the tray's open end at u = 1, where the fingers take one).</summary>
        public static Image TrayMatches() => Make(128, 64, (u, v) =>
        {
            var stick = (float)Math.Abs(Math.Sin(v * Math.PI * 14f));
            var wood = 0.78f + (Fbm(u, v, 3, 40, 2, 351) - 0.5f) * 0.12f;
            var l = wood * (0.7f + 0.3f * stick);
            var head = 1f - Step(0.1f, 0.14f, u + (Fbm(0.3f, v, 1, 14, 1, 352) - 0.5f) * 0.05f);
            return new[] { Lerp(l, 0.33f, head), Lerp(l * 0.86f, 0.16f, head), Lerp(l * 0.66f, 0.1f, head) };
        });

        /// <summary>Match wood (aspen): pale, with a faint grain along the stick (v along).</summary>
        public static Image Wood() => Make(32, 128, (u, v) =>
        {
            var grain = Fbm(u, v, 6, 2, 2, 361) - 0.5f;
            var l = 0.86f + grain * 0.12f;
            return new[] { l, l * 0.85f, l * 0.64f };
        });

        /// <summary>A match head: dark red-brown, granular.</summary>
        public static Image MatchHead() => Make(32, 32, (u, v) =>
        {
            var grit = Fbm(u, v, 12, 12, 2, 371) - 0.5f;
            var l = 0.36f + grit * 0.18f;
            return new[] { l, l * 0.42f, l * 0.3f };
        });

        /// <summary>Char on a burnt match or a spent head: black, slightly grey-cracked.</summary>
        public static Image Char() => Make(32, 32, (u, v) =>
        {
            var crack = Step(0.6f, 0.8f, Fbm(u, v, 10, 10, 2, 381));
            var l = 0.06f + crack * 0.14f;
            return new[] { l, l, l };
        });

        /// <summary>A storm match's long coating: grey-brown and granular, a red tip at the end (v = 1).</summary>
        public static Image HuntCoat() => Make(32, 128, (u, v) =>
        {
            var grit = Fbm(u, v, 12, 40, 2, 391) - 0.5f;
            var l = 0.42f + grit * 0.15f;
            var tip = Step(0.88f, 0.94f, v);
            return new[] { Lerp(l * 1.05f, 0.62f, tip), Lerp(l, 0.12f, tip), Lerp(l * 0.9f, 0.1f, tip) };
        });

        /// <summary>The blister card: grey clear-plastic bumps over a pale printed card.</summary>
        public static Image Card() => Make(128, 128, (u, v) =>
        {
            var grain = (Fbm(u, v, 30, 30, 2, 401) - 0.5f) * 0.05f;
            var stripe = Step(0.86f, 0.88f, u) * 0.25f;
            var l = 0.86f + grain - stripe;
            return new[] { l, l * 0.98f, l * 0.94f };
        });

        // --- tool meshes ---------------------------------------------------------------------------------------

        /// <summary>An axis-aligned box (6 faces, or without the faces listed in `skip`: "-x", "+x", ...), UVs per face.</summary>
        private static void Box(Mesh m, float x0, float x1, float y0, float y1, float z0, float z1, string skip = "")
        {
            void Face(V3 a, V3 b, V3 c, V3 d, V3 n)
            {
                var i0 = m.Add(a, n, 0f, 0f);
                var i1 = m.Add(b, n, 1f, 0f);
                var i2 = m.Add(c, n, 1f, 1f);
                var i3 = m.Add(d, n, 0f, 1f);
                m.Quad(i0, i1, i2, i3, n);
            }

            if (!skip.Contains("-x")) Face(new V3(x0, y0, z0), new V3(x0, y1, z0), new V3(x0, y1, z1), new V3(x0, y0, z1), new V3(-1f, 0f, 0f));
            if (!skip.Contains("+x")) Face(new V3(x1, y0, z0), new V3(x1, y1, z0), new V3(x1, y1, z1), new V3(x1, y0, z1), new V3(1f, 0f, 0f));
            if (!skip.Contains("-y")) Face(new V3(x0, y0, z0), new V3(x1, y0, z0), new V3(x1, y0, z1), new V3(x0, y0, z1), new V3(0f, -1f, 0f));
            if (!skip.Contains("+y")) Face(new V3(x0, y1, z0), new V3(x1, y1, z0), new V3(x1, y1, z1), new V3(x0, y1, z1), new V3(0f, 1f, 0f));
            if (!skip.Contains("-z")) Face(new V3(x0, y0, z0), new V3(x1, y0, z0), new V3(x1, y1, z0), new V3(x0, y1, z0), new V3(0f, 0f, -1f));
            if (!skip.Contains("+z")) Face(new V3(x0, y0, z1), new V3(x1, y0, z1), new V3(x1, y1, z1), new V3(x0, y1, z1), new V3(0f, 0f, 1f));
        }

        /// <summary>Moves the vertices added since `from` by (dx, dy, dz).</summary>
        private static void Move(Mesh m, int from, float dx, float dy, float dz)
        {
            for (var i = from; i < m.Count; i++)
            {
                m.Vertices[i * 3] += dx;
                m.Vertices[i * 3 + 1] += dy;
                m.Vertices[i * 3 + 2] += dz;
            }
        }

        /// <summary>Turns the vertices added since `from` from "along z" to "along y" (a wheel's axle), keeping them
        /// facing out.</summary>
        private static void ZToY(Mesh m, int from, List<int> tris, int trisFrom)
        {
            for (var i = from; i < m.Count; i++)
            {
                var y = m.Vertices[i * 3 + 2];
                m.Vertices[i * 3 + 2] = m.Vertices[i * 3 + 1];
                m.Vertices[i * 3 + 1] = y;
                var ny = m.Normals[i * 3 + 2];
                m.Normals[i * 3 + 2] = m.Normals[i * 3 + 1];
                m.Normals[i * 3 + 1] = ny;
            }

            for (var k = trisFrom; k < tris.Count; k += 3)
            {
                var t = tris[k + 1];
                tris[k + 1] = tris[k + 2];
                tris[k + 2] = t;
            }
        }

        /// <summary>A knurled wheel at the origin, its axle along y.</summary>
        public static Mesh Wheel(float radius, float width)
        {
            var m = new Mesh();
            var list = m.Submeshes[0];
            Tube(m, -width / 2f, width / 2f, (a, t) => radius, 1, true, true, 0f, 1f, new[] { 0f, 0f, 0.1f });
            ZToY(m, 0, list, 0);
            return m;
        }

        /// <summary>The Zibbo's case: submesh 0 the case (open at the top, where the insert sits).</summary>
        public static Mesh ZibboCase()
        {
            var m = new Mesh();
            RoundBox(m, -ToolGeometry.ZibboHalfX, ToolGeometry.ZibboHalfX, ToolGeometry.ZibboHalfY, 0.004f,
                ToolGeometry.ZibboCaseTop, ToolGeometry.ZibboCaseBottom, 0f, 0.0015f, false, true, 1f / 0.04f);
            return m;
        }

        /// <summary>The insert's chimney above the case (vented, open on top), with the cam beside the wheel.</summary>
        public static Mesh ZibboChimney()
        {
            var m = new Mesh();
            RoundBox(m, -0.0115f, 0.0125f, 0.0058f, 0.0014f, ToolGeometry.ZibboCaseTop + 0.001f, -0.0245f, 0f, 0f, true, false, 1f / 0.017f);
            var from = m.Count;
            Box(m, -0.0135f, -0.0115f, -0.0035f, 0.0035f, -0.0215f, -0.012f);
            return m;
        }

        /// <summary>The lid, built about its hinge (the transform sits at ToolGeometry.ZibboHinge and turns about y).</summary>
        public static Mesh ZibboLid()
        {
            var m = new Mesh();
            var h = ToolGeometry.ZibboHinge;
            RoundBox(m, -ToolGeometry.ZibboHalfX, ToolGeometry.ZibboHalfX, ToolGeometry.ZibboHalfY, 0.004f,
                ToolGeometry.ZibboLidTop, ToolGeometry.ZibboCaseTop, 0.0015f, 0f, true, false, 1f / 0.02f);
            Move(m, 0, -h[0], -h[1], -h[2]);
            return m;
        }

        /// <summary>The SurvL body: submesh 0 the orange body, 1 the grey band and the chimney insert.</summary>
        public static Mesh SurvBody()
        {
            var m = new Mesh();
            Tube(m, ToolGeometry.SurvBodyTop, ToolGeometry.SurvBodyBottom, (a, t) =>
            {
                // three shallow grip rings
                var z = Lerp(ToolGeometry.SurvBodyTop, ToolGeometry.SurvBodyBottom, t);
                var ring = Math.Abs(Math.Sin((z - 0.004f) / 0.009f * Math.PI)) < 0.25f && z > 0.004f ? -0.0004f : 0f;
                return ToolGeometry.SurvRadius + ring;
            }, 24, false, true, 0f, 1f, new[] { 0f, 0f, 1f });
            m.NextSubmesh();
            Tube(m, ToolGeometry.SurvBandTop, ToolGeometry.SurvBodyTop, (a, t) => ToolGeometry.SurvRadius + 0.0005f, 1, true, false);
            Tube(m, ToolGeometry.SurvInsertTop, ToolGeometry.SurvBandTop, (a, t) => ToolGeometry.SurvInsertRadius, 2, false, false);
            return m;
        }

        /// <summary>The screw cap, its origin at the middle of its open end (it sits at (0, 0, SurvBodyTop), closed).</summary>
        public static Mesh SurvCap()
        {
            var m = new Mesh();
            Tube(m, -ToolGeometry.SurvCapLength, 0f, (a, t) =>
            {
                var knurl = (float)Math.Abs(Math.Sin(a * Math.PI * 40)) * 0.00025f;
                return ToolGeometry.SurvCapRadius + knurl;
            }, 4, true, false, 0f, 1f, new[] { 0f, 0f, 1f });
            return m;
        }

        /// <summary>Matchbox sleeve: submesh 0 the label faces (+-y), 1 the striker faces (+-z); open at both x ends.</summary>
        public static Mesh MatchboxSleeve()
        {
            var m = new Mesh();
            float hx = ToolGeometry.BoxHalfX, hy = ToolGeometry.BoxHalfY, hz = ToolGeometry.BoxHalfZ;
            Box(m, -hx, hx, -hy, hy, -hz, hz, "-x+x-z+z");
            m.NextSubmesh();
            Box(m, -hx, hx, -hy, hy, -hz, hz, "-x+x-y+y");
            return m;
        }

        /// <summary>The tray (origin at the sleeve's centre when closed; slides along +x): submesh 0 cardboard walls,
        /// 1 the matches in it seen from the open +y side (heads toward +x).</summary>
        public static Mesh MatchboxTray()
        {
            var m = new Mesh();
            float hx = ToolGeometry.BoxHalfX - 0.0005f, hy = ToolGeometry.BoxHalfY - 0.0004f, hz = ToolGeometry.BoxHalfZ - 0.0004f;
            Box(m, -hx, hx, -hy, hy, -hz, hz, "+y");
            m.NextSubmesh();
            Box(m, -hx + 0.001f, hx - 0.001f, -hy, hy - 0.0015f, -hz + 0.0006f, hz - 0.0006f, "-x+x-y-z+z");
            return m;
        }

        /// <summary>A match along +z from its tail (0) to the head: submesh 0 the square stick, 1 the head.</summary>
        public static Mesh Match()
        {
            var m = new Mesh();
            var w = ToolGeometry.MatchHalfWidth;
            Box(m, -w, w, -w, w, 0f, ToolGeometry.MatchLength - ToolGeometry.MatchHeadLength * 0.5f);
            m.NextSubmesh();
            var z0 = ToolGeometry.MatchLength - ToolGeometry.MatchHeadLength;
            Tube(m, z0, ToolGeometry.MatchLength, (a, t) =>
                ToolGeometry.MatchHeadRadius * (float)Math.Sqrt(Math.Max(0.02, 1 - Math.Pow(t * 2 - 1, 2))), 6, false, false);
            return m;
        }

        /// <summary>A storm match: submesh 0 the stick, 1 the long coated head.</summary>
        public static Mesh HuntMatch()
        {
            var m = new Mesh();
            var w = ToolGeometry.HuntHalfWidth;
            Box(m, -w, w, -w, w, 0f, ToolGeometry.HuntLength - ToolGeometry.HuntCoatLength);
            m.NextSubmesh();
            var z0 = ToolGeometry.HuntLength - ToolGeometry.HuntCoatLength;
            Tube(m, z0, ToolGeometry.HuntLength, (a, t) =>
            {
                var r = ToolGeometry.HuntCoatRadius * (1f - 0.1f * t);
                if (t < 0.06f) r *= (float)Math.Sqrt(t / 0.06f) * 0.6f + 0.4f;
                if (t > 0.94f) r *= (float)Math.Sqrt(Math.Max(0.02, (1f - t) / 0.06f));
                return r;
            }, 10, false, false);
            return m;
        }

        /// <summary>The blister card: submesh 0 the card, 1 the clear bumps over the matches (along x, heads at +x).</summary>
        public static Mesh HuntCard()
        {
            var m = new Mesh();
            float hx = ToolGeometry.CardHalfX, hz = ToolGeometry.CardHalfZ;
            Box(m, -hx, hx, -0.0008f, 0.0008f, -hz, hz);
            m.NextSubmesh();
            for (var i = 0; i < ToolGeometry.CardMatches; i++)
            {
                var z = -hz + 0.008f + i * (2f * hz - 0.016f) / (ToolGeometry.CardMatches - 1);
                var from = m.Count;
                var trisFrom = m.Submeshes[m.Submesh].Count;
                Tube(m, -0.038f, 0.038f, (a, t) => 0.0034f, 1, true, true);
                // the tube runs along z: turn it to run along x, half above the card (+y)
                for (var k = from; k < m.Count; k++)
                {
                    var x = m.Vertices[k * 3 + 2];
                    var y = m.Vertices[k * 3 + 1];
                    var zz = m.Vertices[k * 3];
                    m.Vertices[k * 3] = x;
                    m.Vertices[k * 3 + 1] = Math.Abs(y) * 0.7f + 0.0008f;
                    m.Vertices[k * 3 + 2] = zz + z;
                    var nx = m.Normals[k * 3 + 2];
                    var nz = m.Normals[k * 3];
                    m.Normals[k * 3] = nx;
                    m.Normals[k * 3 + 2] = nz;
                    m.Normals[k * 3 + 1] = Math.Abs(m.Normals[k * 3 + 1]);
                }

                // the axis swap mirrors: flip the new triangles back to face out
                var list = m.Submeshes[m.Submesh];
                for (var k = trisFrom; k < list.Count; k += 3)
                {
                    var t = list[k + 1];
                    list[k + 1] = list[k + 2];
                    list[k + 2] = t;
                }
            }

            return m;
        }

        /// <summary>The striker strip along the card's -z edge.</summary>
        public static Mesh CardStriker()
        {
            var m = new Mesh();
            Box(m, -ToolGeometry.CardHalfX + 0.004f, ToolGeometry.CardHalfX - 0.004f, -0.0012f, 0.0012f, -ToolGeometry.CardHalfZ - 0.0012f, -ToolGeometry.CardHalfZ);
            return m;
        }
    }
}
