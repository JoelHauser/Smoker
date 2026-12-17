using System;
using System.Threading.Tasks;

namespace Smoker.Client
{
    internal static partial class CigaretteArt
    {
        // --- the golden cigarette (1 in 100) -------------------------------------------------------------------

        /// <summary>Where round the cigarette the SPT stamp sits (0..1 of a turn from its local +x toward +y): the side
        /// that faces the eye when the PMC brings it up to read it (tools/clips/golden.py reports it as "stamp u").</summary>
        public static float GoldStampU = 0.813f;

        /// <summary>The stamp's letters run toward the tip (true) or toward the filter (false): left to right as the
        /// PMC holds it up to read (golden.py reports which).</summary>
        public static bool GoldTextToTip = false;

        // the stamp: its centre this far past the filter joint (paper start), its half length (along) and half height
        // (round), mm. Clear of the burn: the paper is never burnt shorter than 17.6 mm (CigaretteBurn MaxBurn 0.64), and
        // clear of the fingers: the pinch's pads reach 3.6 cm from the filter end (0.8 mm past the joint), the V's 3.4 cm
        // (2026-11-28: at 4.0 mm the pinch covered it when the PMC held it up to read)
        public const float StampCentreMm = 13.0f, StampHalfAlongMm = 3.3f, StampHalfRoundMm = 1.75f, StampCornerMm = 0.18f;
        private const float PaperLengthMm = 49f, PaperRadiusMm = 3.9f;

        // the golden paper's maps: ~41 texels per mm both ways, so the engraving's walls are 3-4 texels wide
        public const int GoldW = 1024, GoldH = 2048;

        // the engraving (mm): letters cut to a flat floor with sloped walls; the frame round them and the two rings by
        // the filter joint are V lines from a graver
        private const float CutDepth = 0.035f, CutWall = 0.075f;
        private const float FrameInset = 0.16f, FrameHalf = 0.055f, FrameDepth = 0.02f;
        private const float RingHalf = 0.05f, RingDepth = 0.016f;
        private const float GrainDepth = 0.0012f;           // the brushed grain's relief (normal map only)

        /// <summary>The golden paper's surface, sampled once (GoldW x GoldH, rows from v = 0 at the filter joint):
        /// height (mm, 0 = the polished surface), how deep in a cut each texel is (0..1: the letters' floors), the worn
        /// rims round the cuts (0..1), and a slow tone variation (about 1).</summary>
        public sealed class GoldSurface
        {
            public readonly float[] Height = new float[GoldW * GoldH];
            public readonly float[] Recess = new float[GoldW * GoldH];
            public readonly float[] Rim = new float[GoldW * GoldH];
            public readonly float[] Tone = new float[GoldW * GoldH];
        }

        private static readonly object GoldLock = new object();
        private static GoldSurface _goldSurface;
        private static Image _goldPaperGame, _goldPaperStandard, _goldPaperNormal, _goldFilterGame;

        /// <summary>Starts building the golden textures on a worker thread (raid start), so the first golden cigarette
        /// does not wait for them on the main thread.</summary>
        public static void PrewarmGold() => Task.Run(() =>
        {
            GoldPaperNormal();
            GoldPaper(true);
            GoldFilter(true);
        });

        public static GoldSurface Gold()
        {
            lock (GoldLock)
            {
                if (_goldSurface != null)
                {
                    return _goldSurface;
                }

                var s = new GoldSurface();
                var circ = 2f * (float)Math.PI * PaperRadiusMm;
                // the paper's mesh maps u = 0.5 - angle (CigaretteArt.PrintedCylinder, 1.0.6: so prints read the right way round):
                // the stamp's u for its angle, and the round axis runs the other way (2026-12-16, Joel: the golden stamp read
                // backwards; it was laid out on the old counter-clockwise mapping)
                var stampU = 0.5f - GoldStampU;
                Parallel.For(0, GoldH, y =>
                {
                    var v = (y + 0.5f) / GoldH;
                    var along = v * PaperLengthMm;
                    var x = along - StampCentreMm;
                    for (var xi = 0; xi < GoldW; xi++)
                    {
                        var u = (xi + 0.5f) / GoldW;
                        var du = u - stampU;
                        du -= (float)Math.Floor(du + 0.5f);
                        var yr = du * circ;
                        var i = y * GoldW + xi;
                        float h = 0f, recess = 0f, rim = 0f;

                        // the two fine rings by the filter joint
                        h = Math.Min(h, -RingDepth * Math.Max(0f, 1f - Math.Abs(along - 0.45f) / RingHalf));
                        h = Math.Min(h, -RingDepth * Math.Max(0f, 1f - Math.Abs(along - 0.8f) / RingHalf));

                        if (Math.Abs(x) < StampHalfAlongMm + 0.3f && Math.Abs(yr) < StampHalfRoundMm + 0.3f)
                        {
                            // the frame: one V line round the plate's rounded outline
                            var d = RoundBox(x, yr, StampHalfAlongMm, StampHalfRoundMm, StampCornerMm);
                            var g = Math.Abs(d + FrameInset);
                            h = Math.Min(h, -FrameDepth * Math.Max(0f, 1f - g / FrameHalf));
                            rim = Math.Max(rim, 0.6f * (1f - Step(FrameHalf, FrameHalf + 0.07f, g)) * Step(FrameHalf * 0.6f, FrameHalf, g));

                            // the letters, cut in (negative inside): sloped walls to a flat floor
                            var tx = GoldTextToTip ? x : -x;
                            var ty = GoldTextToTip ? -yr : yr;
                            const float scale = 2.3f / 3.6f;            // 2.3 mm cap height
                            var dl = Letters(tx / scale, ty / scale) * scale;
                            var cut = Clamp01(-dl / CutWall);
                            cut = cut * cut * (3f - 2f * cut) * 0.35f + cut * 0.65f;   // a crisp wall, its foot eased
                            h = Math.Min(h, -CutDepth * cut);
                            recess = Math.Max(recess, Clamp01((-dl - CutWall * 0.6f) / (CutWall * 0.8f)));
                            rim = Math.Max(rim, (1f - Step(0f, 0.09f, dl)) * (dl > -0.01f ? 1f : 0f));
                        }

                        // brushed along the length: fine lines round the cigarette, slow along it
                        var brush = Fbm(u, v, 260, 5, 2, 41) - 0.5f;
                        h += brush * GrainDepth;
                        s.Height[i] = h;
                        s.Recess[i] = recess;
                        s.Rim[i] = rim;
                        // controlled variation: a slow tonal drift and a little finer mottling, a few percent each
                        s.Tone[i] = 1f + (Fbm(u, v, 3, 6, 3, 43) - 0.5f) * 0.07f + (Fbm(u, v, 40, 70, 2, 42) - 0.5f) * 0.03f + brush * 0.05f;
                    }
                });
                _goldSurface = s;
                return s;
            }
        }

        /// <summary>Polished gold paper (u round, v along the 49 mm from the filter end) with the SPT stamp engraved in
        /// it: the cut letters' floors darker and dull (old polish and grime settle there), their rims a touch brighter
        /// and glossier (worn smooth by fingers). game: for EFT's p0/Reflective/Bumped Specular (the Gold Zibbo's shader:
        /// the gold is its specular and reflection colour, the albedo is the Zibbo's warm base, alpha = gloss);
        /// otherwise for the Standard fallback (metallic: the albedo is the gold, alpha unused).</summary>
        public static Image GoldPaper(bool game)
        {
            lock (GoldLock)
            {
                if (game ? _goldPaperGame != null : _goldPaperStandard != null)
                {
                    return game ? _goldPaperGame : _goldPaperStandard;
                }
            }

            var s = Gold();
            var img = new Image(GoldW, GoldH);
            Parallel.For(0, GoldH, y =>
            {
                for (var x = 0; x < GoldW; x++)
                {
                    var i = y * GoldW + x;
                    var k = s.Tone[i];
                    var recess = s.Recess[i];
                    var rim = s.Rim[i];
                    // grime in the cuts, deepest along their walls' feet
                    var cutShade = Clamp01(-s.Height[i] / CutDepth);
                    var dark = 1f - 0.42f * cutShade - 0.12f * recess;
                    var lift = 1f + 0.08f * rim;
                    if (game)
                    {
                        // the Gold Zibbo's body: albedo (0.45, 0.37, 0.03), gloss 0.39 (lighters_d_gold, measured)
                        var r = 0.46f * k * dark * lift;
                        var g = 0.37f * k * dark * lift * (1f - 0.08f * recess);
                        var b = 0.05f * k * dark;
                        var gloss = (0.42f + (k - 1f) * 0.6f) * (1f - 0.75f * recess) + 0.16f * rim;
                        img.Set(x, y, r, g, b, Clamp01(gloss));
                    }
                    else
                    {
                        img.Set(x, y, 1.00f * k * dark * lift, 0.74f * k * dark * lift, 0.30f * k * dark, 1f);
                    }
                }
            });
            lock (GoldLock)
            {
                if (game)
                {
                    _goldPaperGame = img;
                }
                else
                {
                    _goldPaperStandard = img;
                }
            }

            return img;
        }

        /// <summary>The golden paper's normal map from its height: tangent space (x round the cigarette = +u, y along it =
        /// +v), packed as EFT's own normal maps are (DXT5nm: x in alpha, y in green, red 1), which reads the same through
        /// Unity's UnpackNormal either way. Linear, not sRGB.</summary>
        public static Image GoldPaperNormal()
        {
            lock (GoldLock)
            {
                if (_goldPaperNormal != null)
                {
                    return _goldPaperNormal;
                }
            }

            var s = Gold();
            var img = new Image(GoldW, GoldH);
            var pu = 2f * (float)Math.PI * PaperRadiusMm / GoldW;   // mm per texel round
            var pv = PaperLengthMm / GoldH;                          // mm per texel along
            Parallel.For(0, GoldH, y =>
            {
                var y0 = Math.Max(0, y - 1);
                var y1 = Math.Min(GoldH - 1, y + 1);
                for (var x = 0; x < GoldW; x++)
                {
                    var x0 = (x + GoldW - 1) % GoldW;
                    var x1 = (x + 1) % GoldW;
                    var dhdu = (s.Height[y * GoldW + x1] - s.Height[y * GoldW + x0]) / (2f * pu);
                    var dhdv = (s.Height[y1 * GoldW + x] - s.Height[y0 * GoldW + x]) / ((y1 - y0) * pv);
                    float nx = -dhdu, ny = -dhdv, nz = 1f;
                    var l = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    nx /= l;
                    ny /= l;
                    img.Set(x, y, 1f, ny * 0.5f + 0.5f, ny * 0.5f + 0.5f, nx * 0.5f + 0.5f);
                }
            });
            lock (GoldLock)
            {
                _goldPaperNormal = img;
            }

            return img;
        }

        /// <summary>The golden cigarette's tipping paper (u round, v along the 23 mm): the cork print kept as a pattern in
        /// darker antique gold, so it still reads as a filter; satin, not polished. game: for the Gold Zibbo's shader
        /// (albedo in the Zibbo's range, alpha = gloss), otherwise for the Standard fallback.</summary>
        public static Image GoldFilter(bool game)
        {
            lock (GoldLock)
            {
                if (game && _goldFilterGame != null)
                {
                    return _goldFilterGame;
                }
            }

            var img = Make(512, 512, (u, v) =>
            {
                var c = Cork(u, v, 1f);
                var l = (c[0] * 0.3f + c[1] * 0.59f + c[2] * 0.11f) / 0.6f;
                var k = 0.70f + 0.45f * l;
                return game
                    ? new[] { 0.40f * k, 0.30f * k, 0.05f * k, 0.22f + 0.10f * (l - 0.5f) }
                    : new[] { 0.86f * k, 0.62f * k, 0.26f * k };
            });
            if (game)
            {
                lock (GoldLock)
                {
                    _goldFilterGame = img;
                }
            }

            return img;
        }

        /// <summary>The golden cigarette's filter end (the FilterStain part: its last 4 mm round and the end face, laid out as
        /// FilterEndFor): the gold tipping carried on round to the end, and the face a warm champagne acetate with its fibres and
        /// a faint tobacco-brown heart, never the brands' white (Joel 2026-12-04: "I do not like the white butt"). game: the gold
        /// shader's maps (alpha = the shine: low on the fibres, so the face reads as filter, not metal).</summary>
        public static Image GoldFilterEnd(bool game) => Make(256, 64, (u, v) =>
        {
            if (u < 0.75f)
            {
                var c = Cork(u / 0.75f, v * 4f / 23f, 1f);
                var l = (c[0] * 0.3f + c[1] * 0.59f + c[2] * 0.11f) / 0.6f;
                var k = 0.70f + 0.45f * l;
                return game
                    ? new[] { 0.40f * k, 0.30f * k, 0.05f * k, 0.22f + 0.10f * (l - 0.5f) }
                    : new[] { 0.86f * k, 0.62f * k, 0.26f * k };
            }

            var x = (u - 0.875f) / 0.125f;
            var y = (v - 0.5f) / 0.5f;
            var rr = (float)Math.Sqrt(x * x + y * y);
            var fibres = Fbm(u * 4f, v, 40, 40, 2, 32) - 0.5f;
            var w = 0.92f + fibres * 0.16f;
            var heart = (1f - Step(0.1f, 0.55f, rr)) * 0.22f;            // where the lips and the draw darken it
            var rim = Step(0.88f, 0.96f, rr);                           // the gold tipping's edge round the face
            float[] face = game ? new[] { 0.50f, 0.40f, 0.22f } : new[] { 0.86f, 0.73f, 0.50f };
            float[] brown = game ? new[] { 0.30f, 0.20f, 0.09f } : new[] { 0.55f, 0.38f, 0.20f };
            float[] edge = game ? new[] { 0.40f, 0.30f, 0.05f } : new[] { 0.86f, 0.62f, 0.26f };
            var px = new float[game ? 4 : 3];
            for (var i = 0; i < 3; i++)
            {
                px[i] = Lerp(Lerp(face[i] * w, brown[i], heart), edge[i], rim);
            }

            if (game)
            {
                px[3] = Lerp(0.05f + 0.03f * fibres, 0.22f, rim);
            }

            return px;
        });
    }
}
