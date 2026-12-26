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
        internal const int TipSides = 44;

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

        // scratch for the rebuilds (several a second while a cigarette burns), one set per thread: the tests run in parallel
        [ThreadStatic] private static V3[,] _tipPoints;
        [ThreadStatic] private static float[] _tipLine, _tipEnd;
        private const int MostTipRings = 19;                          // the ash's: 15 along it and 4 over its end

        // a cigar burns evener for its size, and its ash starts as a flat grey face
        private const float CigarLine = 0.45f;

        private static float[] Line(float burnt, int seed, bool cigar)
        {
            var line = _tipLine ?? (_tipLine = new float[TipSides]);
            for (var j = 0; j < TipSides; j++)
            {
                line[j] = Front(j / (float)TipSides, burnt, seed) * (cigar ? CigarLine : 1f);
            }

            return line;
        }

        /// <summary>at: the point at side j (a = j / TipSides round it) of ring i. into: refilled when given. faces: its triangles
        /// too (they never change: a mesh rebuilt in place only needs them once).</summary>
        private static Mesh TipMesh(int rings, Func<float, int, int, V3> at, Func<float, int, (float U, float V)> uv, Mesh into, bool faces,
            Func<float, int, float> glow = null)
        {
            var m = into ?? new Mesh();
            m.Clear();
            var p = _tipPoints ?? (_tipPoints = new V3[MostTipRings + 1, TipSides + 1]);
            for (var i = 0; i <= rings; i++)
            {
                for (var j = 0; j < TipSides; j++)
                {
                    p[i, j] = at(j / (float)TipSides, j, i);
                }

                p[i, TipSides] = p[i, 0];
            }

            for (var i = 0; i <= rings; i++)
            {
                // a ring drawn in to one point (the ash's broken end, its middle): round the wrap gives no direction there. Its normal is
                // the dome's own round its middle (2026-12-04, Joel's screenshot: a black dot in the middle of the ash;
                // the fallback below laid it sideways or to nothing, so the light never reached the end's middle)
                var closed = rings > 0 && i > 0 && (p[i, 0] - p[i, TipSides / 2]).Length < 1e-6f && (p[i, 0] - p[i, TipSides / 4]).Length < 1e-6f;
                var apex = new V3(0f, 0f, 0f);
                if (closed)
                {
                    // the mean of the ring before's own normals (the dome's surface round its middle, already in the mesh)
                    var b0 = m.Count - (TipSides + 1);
                    for (var j = 0; j < TipSides; j++)
                    {
                        apex = apex + new V3(m.Normals[3 * (b0 + j)], m.Normals[3 * (b0 + j) + 1], m.Normals[3 * (b0 + j) + 2]) * (1f / Math.Max(1e-9f,
                            new V3(m.Normals[3 * (b0 + j)], m.Normals[3 * (b0 + j) + 1], m.Normals[3 * (b0 + j) + 2]).Length));
                    }
                }

                for (var j = 0; j <= TipSides; j++)
                {
                    // the surface's own normal, smooth round the wrap
                    var r = p[i, (j + 1) % TipSides] - p[i, (j + TipSides - 1) % TipSides];
                    var l = p[Math.Min(rings, i + 1), j] - p[Math.Max(0, i - 1), j];
                    var n = closed ? apex : V3.Cross(r, l);
                    if (n.Length < 1e-9f)
                    {
                        n = closed ? new V3(0f, 0f, 1f) : p[i, j];
                        if (!closed)
                        {
                            n.Z = 0f;
                        }
                    }

                    var (u, v) = uv(j / (float)TipSides, i);
                    m.Add(p[i, j] * 0.001f, n, u, v);
                    if (glow != null)
                    {
                        m.Glows.Add(glow(j / (float)TipSides % 1f, i));
                    }
                }
            }

            for (var i = 0; i < rings && faces; i++)
            {
                for (var j = 0; j < TipSides; j++)
                {
                    var k = i * (TipSides + 1) + j;
                    m.Quad(k, k + 1, k + TipSides + 2, k + TipSides + 1);
                }
            }

            return m;
        }

        private static V3 Around(float a, float r, float z)
        {
            var ang = a * 2.0 * Math.PI;
            return new V3((float)Math.Cos(ang) * r, (float)Math.Sin(ang) * r, z);
        }

        /// <summary>A cigar being lit: a point of the burning end where it has got to, `k` of the way (0: under the leaf, behind the foot).</summary>
        private static V3 Rising(V3 p, float k, float sink, float under = 0.95f) =>
            new V3(p.X * Lerp(under, 1f, k), p.Y * Lerp(under, 1f, k), Lerp(-0.35f, p.Z - sink, k));

        /// <summary>How far back a cigar's burn line lies while its leaf hasn't burnt back yet: on the foot itself, nearly level.</summary>
        private static float Flat(float line, CigarLight l) => (FrontMm + 0.7f * line) * (1f - l.Out);

        /// <summary>The charred paper: from 1.1 mm back over the unburnt paper to a little under the coal, drawn in toward the burn
        /// line as the paper shrinks.</summary>
        public static Mesh BurnChar(float burnt, int seed, Mesh into = null, bool faces = true, CigarLight? light = null, bool cigar = false)
        {
            const int rings = 8;
            var line = Line(burnt, seed, cigar);
            return TipMesh(rings, (a, j, i) =>
            {
                var t = i / (float)rings;
                var curl = Step(0.55f, 1f, t);
                var r = TipR + 0.012f + 0.05f * Step(0.35f, 0.7f, t) - 0.16f * curl + (Fbm(a, t, 18, 3f, 2, seed + 21) - 0.5f) * 0.14f * curl;
                var p = Around(a, r, Lerp(-1.1f, FrontMm + line[j] + 0.25f, t));
                return light is CigarLight l ? Rising(p, l.Char(a), Flat(line[j], l) * t) : p;
            }, (u, i) => (u, i / (float)rings), into, faces);
        }

        /// <summary>The coal: a thin uneven ring of it on the burn line, broken by crust, narrower where the line lags.</summary>
        public static Mesh BurnCoal(float burnt, int seed, Mesh into = null, bool faces = true, CigarLight? light = null, bool cigar = false)
        {
            const int rings = 5;
            var line = Line(burnt, seed, cigar);
            return TipMesh(rings, (a, j, i) =>
            {
                var t = i / (float)rings * 2f - 1f;                       // -1 paper side .. 1 ash side
                var wide = (0.42f + 0.45f * Fbm(a, burnt, 5, 8f, 2, seed + 31)) * (cigar ? 0.65f : 1f);
                var rise = (1f - t * t) * (0.05f + 0.14f * Fbm(a, burnt, 13, 10f, 2, seed + 32));
                var p = Around(a, TipR - 0.06f + rise, FrontMm + line[j] + t * wide);
                if (!(light is CigarLight l))
                {
                    return p;
                }

                // (being lit: where the ash hasn't covered it yet, the coal lies over the foot itself, in toward the middle)
                var k = l.Coal(a);
                var over = k * (1f - l.Ash(a));
                var inward = Lerp(1f, 0.22f, over * (t + 1f) * 0.5f);
                p = Rising(p, k, Flat(line[j], l));
                var face = 0.06f + 0.16f * Fbm(a, t, 9, 5f, 2, seed + 33);
                return new V3(p.X * inward, p.Y * inward, Lerp(p.Z, Math.Max(p.Z, face), over * Step(-1f, -0.2f, t)));
            }, (u, i) => (u, i / (float)rings), into, faces, light is CigarLight lit ? (a, i) => lit.Coal(a) : (Func<float, int, float>)null);
        }

        /// <summary>The ash, `length` mm past the burn line's middle, bent by `bend` mm at its end toward the angle `bendAt` (a share
        /// of a turn): a column of layers with a ragged foot on the burn line and a broken, leaning end.</summary>
        public static Mesh BurnAsh(float burnt, float length, float bend, float bendAt, int seed, int shape, Mesh into = null, bool faces = true,
            CigarLight? light = null, bool cigar = false)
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
            var line = Line(burnt, seed, cigar);
            // (the end's middle: a cigarette's is a little dome from the start, a cigar's face only domes as its ash gets longer)
            var middle = Math.Max(length, cigar ? 0.4f : 1.2f);
            var dome = cigar ? 0.10f + 0.25f * grown : 0.35f;
            var ends = _tipEnd ?? (_tipEnd = new float[TipSides]);
            for (var j = 0; j < TipSides; j++)
            {
                ends[j] = End(j / (float)TipSides);
            }

            V3 Lit(V3 p, float a, float f) => light is CigarLight l ? Rising(p, Lerp(l.Middle, l.Ash(a), f), FrontMm * (1f - l.Out), 0.84f) : p;

            return TipMesh(column + cap, (a, j, i) =>
            {
                var foot = line[j] + 0.1f;
                var end = Math.Max(foot + 0.3f, ends[j]);
                if (i <= column)
                {
                    var t = i / (float)column;
                    var z = Lerp(foot, end, t);
                    return Lit(Bent(Around(a, AshRadius(a, Math.Max(0f, z), length, s), FrontMm + z), Math.Max(0f, z)), a, 1f);
                }

                // the broken end: in to the middle, lumpy
                var f = 1f - (i - column) / (float)cap;
                var r = AshRadius(a, end, length, s) * f;
                var rough = (Fbm(a, f, 9, 4f, 2, s + 6) - 0.5f) * 0.55f * f * (0.2f + 0.8f * grown);
                var zc = Lerp(middle, end, f) + dome * (float)Math.Sqrt(Math.Max(0f, 1f - f * f)) + rough;
                return Lit(Bent(Around(a, r, FrontMm + zc), zc), a, f);
            }, (u, i) =>
            {
                // (past the map's 9 mm the map runs back the other way, mirrored: clamped, a long ash went on as one grey band)
                if (i <= column)
                {
                    return (u, 0.92f * AshMapV(length * (i / (float)column)));
                }

                var f = 1f - (i - column) / (float)cap;
                return (u, 0.92f * AshMapV(length) + 0.08f * (1f - f) * (AshMapV(length + 0.5f) >= AshMapV(length) ? 1f : -1f));
            }, into, faces, light is CigarLight lit ? (a, i) => lit.Ash(a) : (Func<float, int, float>)null);
        }

        /// <summary>The map's v (0..1) at z mm along the ash: there and back again over AshMapMm.</summary>
        public static float AshMapV(float z)
        {
            var k = Math.Max(0f, z) / AshMapMm;
            var r = k - 2f * (float)Math.Floor(k / 2f);
            return r <= 1f ? r : 2f - r;
        }

        /// <summary>How much ash the ash's map covers along its length, mm: it is laid at its real size, never stretched.</summary>
        public const float AshMapMm = 9f;
    }
}
