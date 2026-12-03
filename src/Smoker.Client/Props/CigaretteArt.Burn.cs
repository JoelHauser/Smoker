using System;

namespace Smoker.Client
{
    internal static partial class CigaretteArt
    {
        // --- the burning end -----------------------------------------------------------------------------------------
        // One irregular burn line (Front) shared by the char on the paper, the coal and the foot of the ash, so they always
        // meet. It is different on every cigarette (seed) and creeps as it burns, never jumping. Millimetres round the paper's
        // own end (z = 0, toward the tip +); angles are a share of a turn.

        private const float TipR = 3.9f;
        private const int TipSides = 44;

        /// <summary>The burn line's middle: this far past the paper's end (the char covers the paper up to it).</summary>
        public const float FrontMm = 2.0f;

        /// <summary>How far the burn line runs ahead (+) or lags at `a` round it, mm, `burnt` (0..1) along the smoke: two broad
        /// tongues and a finer ragged edge. Within about 0.8 mm either way.</summary>
        public static float Front(float a, float burnt, int seed)
        {
            var broad = Fbm(a, burnt, 3, 5f, 2, seed) - 0.5f;
            var ragged = Fbm(a, burnt, 11, 13f, 2, seed + 7) - 0.5f;
            return Math.Max(-0.8f, Math.Min(0.8f, broad * 1.7f + ragged * 0.85f));
        }

        /// <summary>The ash's outline at `a` round it: z mm above the burn line, length mm. Its layers are fixed to its own far
        /// end (measured back from it), so as it grows the old part keeps its shape and new ash comes out at the coal.</summary>
        private static float AshRadius(float a, float z, float length, int seed)
        {
            var back = length - z;                                       // mm back from the broken end: the same ash, however long
            var layer = back / 0.62f + (Fbm(a, back * 0.12f, 5, 3f, 2, seed + 11) - 0.5f) * 1.1f;
            var step = layer - (float)Math.Floor(layer);                 // each puff's layer: a small lip, then in again
            var lip = (step < 0.8f ? step / 0.8f : (1f - step) / 0.2f) * 0.16f;
            var lump = (Fbm(a, back * 0.11f, 6, 4f, 3, seed + 12) - 0.5f) * 0.55f;
            var pore = (Fbm(a, back * 0.2f, 26, 11f, 2, seed + 13) - 0.5f) * 0.20f;
            var flake = Fbm(a, back * 0.09f, 7, 5f, 2, seed + 14);
            var gone = Step(0.63f, 0.74f, flake) * 0.42f * Step(0.2f, 0.9f, z);   // where a flake has come away
            var taper = 0.10f * Step(0.5f, 6f, z) + 0.35f * Step(0.9f, 0f, back);  // a little thinner with age, crumbling at the end
            var grown = 0.1f + 0.9f * Step(0.5f, 2.6f, length);         // (a stub has no room for layers)
            return Math.Max(2.2f, TipR + 0.02f + (lump * Step(0f, 0.8f, z) + lip + pore - gone - taper) * grown);
        }

        private static Mesh TipMesh(int rings, Func<float, int, V3> at, Func<float, int, (float U, float V)> uv)
        {
            var m = new Mesh();
            var grid = new int[rings + 1, TipSides + 1];
            var p = new V3[rings + 1, TipSides + 1];
            for (var i = 0; i <= rings; i++)
            {
                for (var j = 0; j <= TipSides; j++)
                {
                    p[i, j] = at(j == TipSides ? 0f : j / (float)TipSides, i);
                }
            }

            for (var i = 0; i <= rings; i++)
            {
                for (var j = 0; j <= TipSides; j++)
                {
                    // the surface's own normal, smooth round the wrap
                    var r = p[i, (j + 1) % TipSides] - p[i, (j + TipSides - 1) % TipSides];
                    var l = p[Math.Min(rings, i + 1), j] - p[Math.Max(0, i - 1), j];
                    var n = V3.Cross(r, l);
                    if (n.Length < 1e-9f)
                    {
                        n = p[i, j];
                        n.Z = 0f;
                    }

                    var (u, v) = uv(j / (float)TipSides, i);
                    grid[i, j] = m.Add(p[i, j] * 0.001f, n, u, v);
                }
            }

            for (var i = 0; i < rings; i++)
            {
                for (var j = 0; j < TipSides; j++)
                {
                    m.Quad(grid[i, j], grid[i, j + 1], grid[i + 1, j + 1], grid[i + 1, j]);
                }
            }

            return m;
        }

        private static V3 Around(float a, float r, float z)
        {
            var ang = a * 2.0 * Math.PI;
            return new V3((float)Math.Cos(ang) * r, (float)Math.Sin(ang) * r, z);
        }

        /// <summary>The charred paper: from 1.1 mm back over the unburnt paper to a little under the coal, drawn in toward the burn
        /// line as the paper shrinks.</summary>
        public static Mesh BurnChar(float burnt, int seed)
        {
            const int rings = 8;
            float Z(float a, float t) => Lerp(-1.1f, FrontMm + Front(a, burnt, seed) + 0.25f, t);
            return TipMesh(rings, (a, i) =>
            {
                var t = i / (float)rings;
                var curl = Step(0.55f, 1f, t);
                var r = TipR + 0.012f + 0.05f * Step(0.35f, 0.7f, t) - 0.16f * curl + (Fbm(a, t, 18, 3f, 2, seed + 21) - 0.5f) * 0.14f * curl;
                return Around(a, r, Z(a, t));
            }, (u, i) => (u, i / (float)rings));
        }

        /// <summary>The coal: a thin uneven ring of it on the burn line, broken by crust, narrower where the line lags.</summary>
        public static Mesh BurnCoal(float burnt, int seed)
        {
            const int rings = 5;
            return TipMesh(rings, (a, i) =>
            {
                var t = i / (float)rings * 2f - 1f;                       // -1 paper side .. 1 ash side
                var wide = 0.42f + 0.45f * Fbm(a, burnt, 5, 8f, 2, seed + 31);
                var rise = (1f - t * t) * (0.05f + 0.14f * Fbm(a, burnt, 13, 10f, 2, seed + 32));
                return Around(a, TipR - 0.06f + rise, FrontMm + Front(a, burnt, seed) + t * wide);
            }, (u, i) => (u, i / (float)rings));
        }

        /// <summary>The ash, `length` mm past the burn line's middle, bent by `bend` mm at its end toward the angle `bendAt` (a share
        /// of a turn): a column of layers with a ragged foot on the burn line and a broken, leaning end.</summary>
        public static Mesh BurnAsh(float burnt, float length, float bend, float bendAt, int seed, int shape)
        {
            const int column = 15, cap = 4;
            var s = seed + shape * 53;
            var lean = 0.25f + 0.55f * Hash(shape, 41, seed);
            var leanAt = Hash(shape, 42, seed);
            var bx = (float)Math.Cos(bendAt * 2.0 * Math.PI);
            var by = (float)Math.Sin(bendAt * 2.0 * Math.PI);
            V3 Bent(V3 p, float z)
            {
                var k = length > 0.01f ? z / length : 0f;
                var b = bend * k * k;
                return new V3(p.X + bx * b, p.Y + by * b, p.Z - 0.15f * b * k);
            }

            // (a stub of ash is too short to lean or break unevenly: it would fold over itself)
            var grown = Step(0.6f, 3f, length);
            float End(float a) => length + (lean * (float)Math.Cos((a - leanAt) * 2.0 * Math.PI) + (Fbm(a, 0.4f, 8, 2f, 3, s + 5) - 0.5f) * 0.5f) * (0.15f + 0.85f * grown);
            return TipMesh(column + cap, (a, i) =>
            {
                var foot = Front(a, burnt, seed) + 0.1f;
                var end = Math.Max(foot + 0.3f, End(a));
                if (i <= column)
                {
                    var t = i / (float)column;
                    var z = Lerp(foot, end, t);
                    return Bent(Around(a, AshRadius(a, Math.Max(0f, z), length, s), FrontMm + z), Math.Max(0f, z));
                }

                // the broken end: in to the middle, lumpy
                var f = 1f - (i - column) / (float)cap;
                var r = AshRadius(a, end, length, s) * f;
                var rough = (Fbm(a, f, 9, 4f, 2, s + 6) - 0.5f) * 0.55f * f * (0.2f + 0.8f * grown);
                var zc = Lerp(Math.Max(length, 1.2f), end, f) + 0.35f * (float)Math.Sqrt(Math.Max(0f, 1f - f * f)) + rough;
                return Bent(Around(a, r, FrontMm + zc), zc);
            }, (u, i) =>
            {
                if (i <= column)
                {
                    return (u, 0.92f * Math.Min(1f, length * (i / (float)column) / AshMapMm));
                }

                var f = 1f - (i - column) / (float)cap;
                return (u, 0.92f * Math.Min(1f, length / AshMapMm) + 0.08f * (1f - f));
            });
        }

        /// <summary>How much ash the ash's map covers along its length, mm: it is laid at its real size, never stretched.</summary>
        public const float AshMapMm = 9f;
    }
}
