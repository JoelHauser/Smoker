using System;

namespace Smoker.Client
{
    using Vec = CigaretteArt.V3;

    /// <summary>A cigar's mesh from its profile: a rolled leaf body (a rounded, capped head at z 0, the open foot at Length), the paper
    /// band as its own raised strip, wider at the medallion, and the foot (and cut head) as discs of cut tobacco. Submesh 0 is the
    /// wrapper leaf (u once round, v along the surface), submesh 1 everything on the trim sheet: the band, the ends and the cap, a
    /// little round of leaf laid over the head and painted flat (the wrapper's own mapping would pinch to a point there). The
    /// medallion faces +Y.</summary>
    internal static class CigarShape
    {
        /// <summary>The trim sheet's areas (u, v, width, height), v up: tools/art/cigar_art.py paints them from the dumped layout.</summary>
        public static readonly float[] BandRect = { 0f, 0.5f, 1f, 0.5f };
        public static readonly float[] FootRect = { 0.004f, 0.008f, 0.242f, 0.484f };
        public static readonly float[] CutRect = { 0.254f, 0.008f, 0.242f, 0.484f };
        public static readonly float[] CapRect = { 0.504f, 0.008f, 0.242f, 0.484f };

        /// <summary>The band stands this far off the leaf.</summary>
        public const float BandLift = 0.00016f;

        /// <summary>Lying in a box: coarser than the one in the hand (Build's own numbers).</summary>
        public const int BoxSides = 32, BoxRings = 18;

        /// <summary>The largest radius anything of the cigar reaches (lumps and band included): what a box must leave room for.</summary>
        public static float Reach(SmokableProfile p) => p.Radius * 1.004f + BandLift + 0.00004f;

        /// <summary>The leaf's radius at angle a (0..1 of a turn) and z.</summary>
        public static float Radius(SmokableProfile p, float a, float z)
        {
            var r = p.Radius;
            if (z < p.HeadLength)
            {
                // a blunt dome: nearly flat on top, full by the end of the head
                var t = 1f - Math.Max(0f, z) / p.HeadLength;
                r *= (float)Math.Pow(Math.Max(0.0, 1.0 - Math.Pow(t, 2.5)), 0.5);
            }

            // the foot closes in a hair where the leaf was cut
            var toFoot = (p.Length - z) / 0.0022f;
            if (toFoot < 1f)
            {
                r *= 1f - 0.035f * (1f - toFoot) * (1f - toFoot);
            }

            // hand rolled: long soft lumps, none where the head comes to its point
            var ang = a * 2.0 * Math.PI;
            var lump = 0.0026 * Math.Sin(ang * 2.0 + z * 61.0) + 0.0022 * Math.Sin(ang * 3.0 - z * 113.0 + 1.3) + 0.0030 * Math.Sin(z * 74.0 + 0.7);
            return r * (1f + (float)lump * 0.5f - 0.0005f);
        }

        /// <summary>The leaf radius's share of the band's height at angle a: 0 round the back, 1 at the medallion (a 0.25, +Y).</summary>
        public static float Medallion(float a)
        {
            var d = Math.Abs(a - 0.25f);
            d = Math.Min(d, 1f - d);
            var t = Math.Max(0f, 1f - d / 0.17f);
            return t * t * (3f - 2f * t);
        }

        public static float BandHalfAt(SmokableProfile p, float a) => p.BandHalf + (p.MedallionHalf - p.BandHalf) * Medallion(a);

        /// <param name="cut">the head clipped at CutZ, ready to smoke</param>
        /// <param name="sides">round it: 48 in the hand, fewer lying in a box</param>
        public static CigaretteArt.Mesh Build(SmokableProfile p, bool cut, int sides = 48, int rings = 30)
        {
            var m = new CigaretteArt.Mesh();
            Leaf(m, p, sides, rings - rings / 2);
            m.NextSubmesh();
            Cap(m, p, cut ? p.CutZ : 0f, sides, rings / 2);
            Band(m, p, sides);
            Disc(m, p, p.Length, 1f, FootRect, sides);
            if (cut)
            {
                Disc(m, p, p.CutZ, -1f, CutRect, sides);
            }

            return m;
        }

        // --- the one in the hand, in the parts a burning cigarette has (CigarSmoke.Template) ---------------------------------
        /// <summary>From the head to where the burning part starts, the band with it. Submeshes as Build's.</summary>
        public static CigaretteArt.Mesh BuildHead(SmokableProfile p, bool cut, int sides = 48)
        {
            var m = new CigaretteArt.Mesh();
            Leaf(m, p, sides, 10, p.CapZ, p.BurnStart, 0f, 0f, (p.BurnStart - p.CapZ) / (p.Length - p.CapZ));
            m.NextSubmesh();
            Cap(m, p, cut ? p.CutZ : 0f, sides, 15);
            Band(m, p, sides);
            if (cut)
            {
                Disc(m, p, p.CutZ, -1f, CutRect, sides);
            }

            return m;
        }

        /// <summary>The part that burns, about its own middle, v 0..1 along it (BurnV puts it on the leaf's map).</summary>
        public static CigaretteArt.Mesh BuildBody(SmokableProfile p, int sides = 48)
        {
            var m = new CigaretteArt.Mesh();
            Leaf(m, p, sides, 12, p.BurnStart, p.BurnStart + p.BurnLength, p.BurnStart + p.BurnLength * 0.5f, 0f, 1f);
            return m;
        }

        /// <summary>The open foot, at its own origin.</summary>
        public static CigaretteArt.Mesh BuildFoot(SmokableProfile p, int sides = 48)
        {
            var m = new CigaretteArt.Mesh();
            Disc(m, p, p.Length, 1f, FootRect, sides, p.Length);
            return m;
        }

        /// <summary>The leaf from z a to z b, moved back by `origin`, its v from va to vb.</summary>
        private static void Leaf(CigaretteArt.Mesh m, SmokableProfile p, int sides, int rings, float a, float b, float origin, float va, float vb)
        {
            var grid = new int[rings + 1, sides + 1];
            for (var i = 0; i <= rings; i++)
            {
                var z = a + (b - a) * i / rings;
                if (i == rings - 1 && b >= p.Length)
                {
                    z = p.Length - 0.0022f;
                }

                for (var j = 0; j <= sides; j++)
                {
                    var turn = j / (float)sides;
                    var at = Point(p, turn % 1f, z);
                    grid[i, j] = m.Add(new Vec(at.X, at.Y, at.Z - origin), Normal(p, turn % 1f, z), 0.75f - turn, va + (vb - va) * (z - a) / (b - a));
                }
            }

            Rows(m, grid, rings, sides);
        }

        private static Vec Point(SmokableProfile p, float a, float z)
        {
            var r = Radius(p, a, z);
            var ang = a * 2.0 * Math.PI;
            return new Vec((float)Math.Cos(ang) * r, (float)Math.Sin(ang) * r, z);
        }

        /// <summary>From the cap's edge to the foot; v by the way along the surface.</summary>
        private static void Leaf(CigaretteArt.Mesh m, SmokableProfile p, int sides, int rings)
        {
            var zs = new float[rings + 1];
            for (var i = 0; i <= rings; i++)
            {
                zs[i] = p.CapZ + (p.Length - p.CapZ) * i / rings;
            }

            zs[rings - 1] = p.Length - 0.0022f;
            var grid = new int[rings + 1, sides + 1];
            for (var i = 0; i <= rings; i++)
            {
                for (var j = 0; j <= sides; j++)
                {
                    var a = j / (float)sides;
                    grid[i, j] = m.Add(Point(p, a % 1f, zs[i]), Normal(p, a % 1f, zs[i]), 0.75f - a, (zs[i] - p.CapZ) / (p.Length - p.CapZ));
                }
            }

            Rows(m, grid, rings, sides);
        }

        private static void Rows(CigaretteArt.Mesh m, int[,] grid, int rings, int sides)
        {
            for (var i = 0; i < rings; i++)
            {
                for (var j = 0; j < sides; j++)
                {
                    m.Quad(grid[i, j], grid[i, j + 1], grid[i + 1, j + 1], grid[i + 1, j]);
                }
            }
        }

        /// <summary>The head, from its tip (or where it was cut) to the cap's edge: its map is the round cap seen from the end, the way
        /// out from the middle being the way along the surface.</summary>
        private static void Cap(CigaretteArt.Mesh m, SmokableProfile p, float from, int sides, int rings)
        {
            // closest together where the dome turns fastest; measured from the tip even when it is cut, so the leaf stays put
            const int steps = 64;
            var way = new float[steps + 1];
            for (var i = 1; i <= steps; i++)
            {
                way[i] = way[i - 1] + (Point(p, 0f, HeadZ(p, i / (float)steps)) - Point(p, 0f, HeadZ(p, (i - 1) / (float)steps))).Length;
            }

            var start = (float)Math.Sqrt(from / p.CapZ);
            var grid = new int[rings + 1, sides + 1];
            for (var i = 0; i <= rings; i++)
            {
                var t = start + (1f - start) * i / rings;
                var z = HeadZ(p, t);
                var at = t * steps;
                var k = Math.Min(steps - 1, (int)at);
                var f = (way[k] + (way[k + 1] - way[k]) * (at - k)) / way[steps] * 0.5f;
                for (var j = 0; j <= sides; j++)
                {
                    var a = j / (float)sides;
                    var ang = a * 2.0 * Math.PI;
                    grid[i, j] = m.Add(Point(p, a % 1f, z), Normal(p, a % 1f, z),
                        CapRect[0] + CapRect[2] * (0.5f + (float)Math.Cos(ang) * f), CapRect[1] + CapRect[3] * (0.5f + (float)Math.Sin(ang) * f));
                }
            }

            Rows(m, grid, rings, sides);
        }

        private static float HeadZ(SmokableProfile p, float t) => p.CapZ * t * t;

        private static Vec Normal(SmokableProfile p, float a, float z)
        {
            if (z <= 1e-6f)
            {
                return new Vec(0f, 0f, -1f);
            }

            const float da = 0.004f;
            const float dz = 0.0002f;
            var round = Point(p, a + da, z) - Point(p, a - da, z);
            var along = Point(p, a, Math.Min(p.Length, z + dz)) - Point(p, a, Math.Max(0f, z - dz));
            return Vec.Cross(round, along);
        }

        private static void Band(CigaretteArt.Mesh m, SmokableProfile p, int sides)
        {
            // from one side of the overlap under the cigar (-Y) round to the other
            const int across = 4;
            var grid = new int[sides + 1, across + 3];
            for (var j = 0; j <= sides; j++)
            {
                var turn = -0.25f + j / (float)sides;
                var a = (turn + 1f) % 1f;
                var ang = a * 2.0 * Math.PI;
                var half = BandHalfAt(p, a);
                for (var k = 0; k <= across + 2; k++)
                {
                    // the first and last rows are the paper's cut edges, down on the leaf
                    var edge = k == 0 || k == across + 2;
                    var t = Math.Max(0, Math.Min(across, k - 1)) / (float)across;
                    var z = p.BandZ - half + 2f * half * t;
                    var r = Radius(p, a, z) + (edge ? -0.00005f : BandLift);
                    var n = new Vec((float)Math.Cos(ang), (float)Math.Sin(ang), 0f);
                    var v = (z - (p.BandZ - p.MedallionHalf)) / (2f * p.MedallionHalf);
                    grid[j, k] = m.Add(new Vec(n.X * r, n.Y * r, z), n, BandRect[0] + (0.75f - turn) * BandRect[2], BandRect[1] + v * BandRect[3]);
                }
            }

            for (var j = 0; j < sides; j++)
            {
                for (var k = 0; k < across + 2; k++)
                {
                    int a = grid[j, k], b = grid[j + 1, k], c = grid[j + 1, k + 1], e = grid[j, k + 1];
                    if (k == 0 || k == across + 1)
                    {
                        m.Quad(a, b, c, e, new Vec(0f, 0f, k == 0 ? -1f : 1f));      // (the cut edges face along the cigar)
                    }
                    else
                    {
                        m.Quad(a, b, c, e);
                    }
                }
            }
        }

        /// <summary>The cut tobacco at an end, set in a little from the leaf's edge.</summary>
        private static void Disc(CigaretteArt.Mesh m, SmokableProfile p, float z, float facing, float[] rect, int sides, float origin = 0f)
        {
            const int rings = 3;
            var n = new Vec(0f, 0f, facing);
            var full = Math.Max(1e-5f, Radius(p, 0f, z));
            var last = new int[sides + 1];
            for (var i = 0; i <= rings; i++)
            {
                var f = i / (float)rings;
                var row = new int[sides + 1];
                for (var j = 0; j <= sides; j++)
                {
                    var a = j / (float)sides;
                    var ang = a * 2.0 * Math.PI;
                    var r = Radius(p, a % 1f, z) * f;
                    var x = (float)Math.Cos(ang);
                    var y = (float)Math.Sin(ang);
                    // packed leaf, not a flat plate; its rim meets the wrapper's edge
                    var sink = i == rings ? 0f : 0.00022f + (i == 0 ? 0f : 0.00016f * (float)Math.Sin(ang * 3.0 + i * 1.9));
                    row[j] = m.Add(new Vec(x * r, y * r, z - facing * sink - origin), n,
                        rect[0] + rect[2] * (0.5f - 0.5f * facing * x * r / full), rect[1] + rect[3] * (0.5f + 0.5f * y * r / full));
                }

                for (var j = 0; i > 0 && j < sides; j++)
                {
                    m.Quad(last[j], last[j + 1], row[j + 1], row[j], n);
                }

                last = row;
            }
        }
    }
}
