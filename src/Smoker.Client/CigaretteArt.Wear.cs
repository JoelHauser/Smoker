using System;
using System.Threading.Tasks;

namespace Smoker.Client
{
    internal static partial class CigaretteArt
    {
        /// <summary>How many different cigarettes there are in any brand's pack.</summary>
        public const int WearVariants = 8;

        /// <summary>One way a cigarette has been handled: a tone per texel (laid over whatever the brand prints) and a relief (mm),
        /// u round, v along. Most are nearly clean; none is dirty.</summary>
        internal sealed class WearMap
        {
            public int Width, Height;
            public float[] R, G, B, Relief;
        }

        private static readonly object WearLock = new object();
        private static readonly WearMap[] PaperWear = new WearMap[WearVariants], FilterWear = new WearMap[WearVariants];

        /// <summary>0..1, how much this variant has been handled: five of eight hardly, two a little, one carried loose for a while.</summary>
        internal static float Handled(int variant) => new[] { 0.25f, 0.45f, 0.30f, 0.70f, 0.20f, 0.55f, 0.35f, 1.0f }[Wrap(variant)];

        private static int Wrap(int variant) => ((variant % WearVariants) + WearVariants) % WearVariants;

        /// <summary>The variant of a cigarette (its pack and number): the same every time it is looked at. Not the roll the golden
        /// cigarette uses.</summary>
        public static uint WearSeed(string key)
        {
            unchecked
            {
                var h = 2166136261u;
                foreach (var c in "wear:" + key)
                {
                    h = (h ^ c) * 16777619u;
                }

                h ^= h >> 13;
                h *= 0x5bd1e995u;
                return h ^ (h >> 15);
            }
        }

        /// <summary>All of them, on a worker thread at the raid's start.</summary>
        public static void PrewarmWear() => Task.Run(() =>
        {
            for (var i = 0; i < WearVariants; i++)
            {
                Wear(i, false);
                Wear(i, true);
            }
        });

        public static WearMap Wear(int variant, bool filter)
        {
            variant = Wrap(variant);
            var cache = filter ? FilterWear : PaperWear;
            lock (WearLock)
            {
                if (cache[variant] != null)
                {
                    return cache[variant];
                }
            }

            var map = filter ? MakeFilterWear(variant) : MakePaperWear(variant);
            lock (WearLock)
            {
                return cache[variant] = cache[variant] ?? map;
            }
        }

        /// <summary>Distance round a cylinder (u in 0..1 wraps).</summary>
        private static float Round(float a, float b)
        {
            var d = Math.Abs(a - b) % 1f;
            return Math.Min(d, 1f - d);
        }

        private static WearMap MakePaperWear(int variant)
        {
            const int w = 256, h = 512;
            var m = NewWear(w, h);
            var handled = Handled(variant);
            var seed = 300 + variant * 23;
            // creases: short, shallow, slightly bent, mostly round the cigarette as fingers leave them
            var creases = 2 + (int)(handled * 6f);
            var cu = new float[creases];
            var cv = new float[creases];
            var len = new float[creases];
            var lean = new float[creases];
            var depth = new float[creases];
            for (var i = 0; i < creases; i++)
            {
                cu[i] = Hash(i, 1, seed);
                cv[i] = 0.06f + 0.88f * Hash(i, 2, seed);
                len[i] = 0.07f + 0.16f * Hash(i, 3, seed);
                lean[i] = (Hash(i, 4, seed) - 0.5f) * 0.14f;
                depth[i] = (0.35f + 0.65f * Hash(i, 5, seed)) * (0.35f + 0.65f * handled);
            }

            // one or two faint smudges where it was held
            var su = Hash(7, 1, seed);
            var sv = 0.10f + 0.5f * Hash(7, 2, seed);
            var smudge = 0.075f * handled * (0.4f + 0.6f * Hash(7, 3, seed));
            Parallel.For(0, h, y =>
            {
                var v = (y + 0.5f) / h;
                for (var x = 0; x < w; x++)
                {
                    var u = (x + 0.5f) / w;
                    var i = y * w + x;
                    // the paper isn't a drawn tube: low waves and a fine cockle
                    var wave = (Fbm(u, v, 5, 9, 2, seed + 1) - 0.5f) * 0.15f * (0.45f + 0.55f * handled);
                    var cockle = (Fbm(u, v, 26, 70, 2, seed + 2) - 0.5f) * 0.016f;
                    var relief = wave + cockle;
                    var line = 0f;
                    for (var c = 0; c < creases; c++)
                    {
                        var along = Round(u, cu[c]) / len[c];
                        if (along >= 1f)
                        {
                            continue;
                        }

                        var du = u - cu[c];
                        du -= (float)Math.Round(du);
                        var bend = lean[c] * du + 0.006f * (Fbm(u, cv[c], 22, 3, 2, seed + 40 + c) - 0.5f);
                        var off = (v - cv[c] - bend) * 49f;                     // mm
                        if (Math.Abs(off) > 1.2f)
                        {
                            continue;
                        }

                        var k = depth[c] * (1f - along * along);
                        relief -= 0.055f * k * (float)Math.Exp(-off * off / 0.05f);
                        relief += 0.026f * k * (float)Math.Exp(-(off - 0.42f) * (off - 0.42f) / 0.08f);
                        line += k * (float)Math.Exp(-off * off / 0.012f);
                    }

                    var mottle = Fbm(u, v, 9, 22, 3, seed + 3) - 0.5f;
                    var fleck = Step(0.80f, 0.90f, Fbm(u, v, 70, 150, 1, seed + 4)) * (0.35f + 0.65f * handled);
                    var ds = Round(u, su) * PaperRoundMm / 5.5f;
                    var dv = (v - sv) * 49f / 6f;
                    var touch = smudge * (float)Math.Exp(-ds * ds - dv * dv) * (0.6f + 0.8f * Fbm(u, v, 30, 60, 2, seed + 5));
                    // breath and fingers at the filter's end, barely
                    var end = 0.05f * handled * (1f - Step(0f, 0.10f, v));
                    var l = 1f + mottle * (0.030f + 0.045f * handled) - 0.085f * Math.Min(1f, line) - 0.045f * fleck - touch - end;
                    var warm = (touch + end) * 0.9f + 0.03f * fleck + mottle * 0.03f;
                    m.R[i] = l;
                    m.G[i] = l * (1f - 0.35f * Math.Max(0f, warm));
                    m.B[i] = l * (1f - warm);
                    m.Relief[i] = relief;
                }
            });
            return m;
        }

        private static WearMap MakeFilterWear(int variant)
        {
            const int w = 256, h = 256;
            var m = NewWear(w, h);
            var handled = Handled(variant);
            var seed = 700 + variant * 29;
            var pu = Hash(1, 1, seed);
            Parallel.For(0, h, y =>
            {
                var v = (y + 0.5f) / h;
                for (var x = 0; x < w; x++)
                {
                    var u = (x + 0.5f) / w;
                    var i = y * w + x;
                    // squeezed a little between two fingers, opposite sides, and scuffed there
                    var side = (float)Math.Cos((u - pu) * 4f * Math.PI);
                    var zone = (float)Math.Exp(-(v - 0.55f) * (v - 0.55f) / 0.06f);
                    var press = Math.Max(0f, side) * zone * handled;
                    var relief = (Fbm(u, v, 6, 5, 2, seed + 1) - 0.5f) * 0.14f * (0.4f + 0.6f * handled)
                        + (Fbm(u, v, 34, 34, 2, seed + 2) - 0.5f) * 0.008f - 0.07f * press;
                    var scuff = Step(0.62f, 0.80f, Fbm(u, v, 24, 60, 2, seed + 3)) * press;
                    var mottle = Fbm(u, v, 8, 8, 3, seed + 4) - 0.5f;
                    var l = 1f + mottle * 0.10f + 0.12f * scuff - 0.06f * press;
                    m.R[i] = l;
                    m.G[i] = l * (1f + 0.02f * scuff);
                    m.B[i] = l * (1f + 0.05f * scuff - 0.03f * press);
                    m.Relief[i] = relief;
                }
            });
            return m;
        }

        private static WearMap NewWear(int w, int h) => new WearMap
        {
            Width = w, Height = h, R = new float[w * h], G = new float[w * h], B = new float[w * h], Relief = new float[w * h],
        };

        /// <summary>A part's own map (any size, RGBA) with the wear laid over it, in place; alpha kept. vFrom/vTo: the stretch of the
        /// wear this map covers (the filter's end is the first of the filter's 23 mm), uTo: the share of it that is the side.</summary>
        public static void LayWear(byte[] rgba, int width, int height, WearMap wear, float uTo = 1f)
        {
            Parallel.For(0, height, y =>
            {
                var wy = Math.Min(wear.Height - 1, y * wear.Height / height);
                for (var x = 0; x < width; x++)
                {
                    var u = (x + 0.5f) / width;
                    if (u > uTo)
                    {
                        break;
                    }

                    var wx = Math.Min(wear.Width - 1, (int)(u / uTo * wear.Width));
                    var i = (y * width + x) * 4;
                    var k = wy * wear.Width + wx;
                    rgba[i] = Tone(rgba[i], wear.R[k]);
                    rgba[i + 1] = Tone(rgba[i + 1], wear.G[k]);
                    rgba[i + 2] = Tone(rgba[i + 2], wear.B[k]);
                }
            });
        }

        private static byte Tone(byte c, float k)
        {
            var v = c * k + 0.5f;
            return (byte)(v < 0f ? 0f : v > 255f ? 255f : v);
        }

        /// <summary>The wear's normal map (packed as GoldPaperNormal's is).</summary>
        public static Image WearNormal(int variant, bool filter)
        {
            var m = Wear(variant, filter);
            var img = new Image(m.Width, m.Height);
            var pu = PaperRoundMm / m.Width;
            var pv = (filter ? 23f : 49f) / m.Height;
            for (var y = 0; y < m.Height; y++)
            {
                var y0 = Math.Max(0, y - 1);
                var y1 = Math.Min(m.Height - 1, y + 1);
                for (var x = 0; x < m.Width; x++)
                {
                    var x0 = (x + m.Width - 1) % m.Width;
                    var x1 = (x + 1) % m.Width;
                    var nx = -(m.Relief[y * m.Width + x1] - m.Relief[y * m.Width + x0]) / (2f * pu);
                    var ny = -(m.Relief[y1 * m.Width + x] - m.Relief[y0 * m.Width + x]) / ((y1 - y0) * pv);
                    var l = (float)Math.Sqrt(nx * nx + ny * ny + 1f);
                    img.Set(x, y, 1f, ny / l * 0.5f + 0.5f, ny / l * 0.5f + 0.5f, nx / l * 0.5f + 0.5f);
                }
            }

            return img;
        }
    }
}
