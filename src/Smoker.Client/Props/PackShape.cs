using System;
using System.Collections.Generic;
using System.Linq;

namespace Smoker.Client
{
    /// <summary>The opening pack the hands take a cigarette from: a flip-top hard pack cut from the pack's own box. Plain values
    /// and geometry only (no Unity calls), so tests and tools/clips/pack.py (which mirrors the numbers) can read it.
    ///
    /// Every vanilla pack is one sealed 24-vertex box (60.6 x 27.3 x 94.8 mm, no lid, no inside; the four differ only in their
    /// UVs), and a variant uses its base pack's model. So the opening pack is built from that box: its front, back, sides,
    /// top and bottom keep the box's own UVs (or the "faces" layout's), cut on a sloped line into a body and a lid hinged on
    /// the back, with walls of card, an inner collar standing above the front cut and the cigarettes standing on the bottom.
    ///
    /// The pack's frame is the game model's: x across (width), y from the front (0, the icon's face) to the back, z the long
    /// axis with the lid end at -z.</summary>
    internal static class PackShape
    {
        // --- the cut and the card (metres) ----------------------------------------------------------------------------
        /// <summary>The front of the lid comes this far down from the top; the hinge, on the back, this far.</summary>
        public const float FrontCut = 0.021f;
        public const float HingeDrop = 0.015f;
        public const float Wall = 0.0005f;

        /// <summary>The inner collar: inside the walls by Inset, Thick card, standing Rise above the front cut and going Depth
        /// below it; on the front and both sides (open at the back, where the lid hinges).</summary>
        public const float CollarInset = 0.0009f;
        public const float CollarThick = 0.0003f;
        public const float CollarRise = 0.006f;
        public const float CollarDepth = 0.012f;

        /// <summary>The thumb cut-out in the collar's front, as hinge-lid packs have: this wide, with chamfered corners, down to the
        /// body's own edge, so the front row can be pinched.</summary>
        public const float NotchWidth = 0.034f;
        public const float NotchSlope = 0.005f;

        /// <summary>How far the lid opens (deg about the hinge, positive opens; the clips' "PackLid.rx").</summary>
        public const float LidOpen = 85f;

        // --- the cigarettes inside -----------------------------------------------------------------------------------
        /// <summary>Three rows (front to back) of 7, 6 and 7: the twenty of a pack, at this pitch across and between rows.</summary>
        public static readonly int[] Rows = { 7, 6, 7 };
        public const float Pitch = 0.0081f;
        public const float RowPitch = 0.0075f;
        public static int Capacity => Rows.Sum();

        /// <summary>The one the hand takes: front row, middle; it stands this much proud of the rest (the slap pops it up: the clip's).</summary>
        public const int DrawSlot = 3;
        public const float Raise = 0.004f;

        /// <summary>A cigarette's length unlit (filter end to the tobacco end): PropLayout.TipZ (a test holds them equal; the art tool
        /// links this file without Unity).</summary>
        public const float CigaretteLength = 0.0825f;

        public struct Box
        {
            public float X0, X1, Y0, Y1, Z0, Z1;

            public float Width => X1 - X0;
            public float Depth => Y1 - Y0;
            public float Height => Z1 - Z0;

            /// <summary>The front cut's height (z) and the hinge's (both above the middle: z down from the lid end).</summary>
            public float FrontZ => Z0 + FrontCut;
            public float HingeZ => Z0 + HingeDrop;

            /// <summary>The hinge line (x along it) the lid turns about: on the back face, at the hinge's height.</summary>
            public CigaretteArt.V3 Hinge => new CigaretteArt.V3((X0 + X1) * 0.5f, Y1, HingeZ);

            /// <summary>The cut's z at depth y (front to back it rises from the front cut to the hinge).</summary>
            public float CutZ(float y) => FrontZ + (HingeZ - FrontZ) * (y - Y0) / Depth;
        }

        /// <summary>A face of the source box: its outward axis (0 x, 1 y, 2 z) and sign, and its corners' positions and UVs.</summary>
        public sealed class Face
        {
            public int Axis;
            public int Sign;
            public CigaretteArt.V3[] Corners = new CigaretteArt.V3[4];
            public float[] Uvs = new float[8];

            /// <summary>The UV at a point on (or near) the face: bilinear over its corners, which are at the face's extremes.</summary>
            public (float U, float V) UvAt(CigaretteArt.V3 p)
            {
                int a = (Axis + 1) % 3, b = (Axis + 2) % 3;
                float Get(CigaretteArt.V3 v, int i) => i == 0 ? v.X : i == 1 ? v.Y : v.Z;
                float aMin = Corners.Min(c => Get(c, a)), aMax = Corners.Max(c => Get(c, a));
                float bMin = Corners.Min(c => Get(c, b)), bMax = Corners.Max(c => Get(c, b));
                var sa = (Get(p, a) - aMin) / Math.Max(aMax - aMin, 1e-9f);
                var sb = (Get(p, b) - bMin) / Math.Max(bMax - bMin, 1e-9f);
                var uv = new float[2];
                for (var k = 0; k < 2; k++)
                {
                    float At(bool hiA, bool hiB)
                    {
                        for (var c = 0; c < 4; c++)
                        {
                            var ca = Get(Corners[c], a) > (aMin + aMax) * 0.5f;
                            var cb = Get(Corners[c], b) > (bMin + bMax) * 0.5f;
                            if (ca == hiA && cb == hiB)
                            {
                                return Uvs[c * 2 + k];
                            }
                        }

                        return Uvs[k];
                    }

                    var lo = At(false, false) + (At(true, false) - At(false, false)) * sa;
                    var hi = At(false, true) + (At(true, true) - At(false, true)) * sa;
                    uv[k] = lo + (hi - lo) * sb;
                }

                return (uv[0], uv[1]);
            }
        }

        /// <summary>The box's bounds and its six faces from a 24-vertex box (positions xyz, normals xyz, uvs uv): grouped by
        /// normal. Null if it isn't one (not 6 faces of 4 corners on the box's planes).</summary>
        public static (Box Box, Face[] Faces)? FromVertices(IList<float> xyz, IList<float> normals, IList<float> uvs)
        {
            var n = xyz.Count / 3;
            if (n != 24 || normals.Count != xyz.Count || uvs.Count != n * 2)
            {
                return null;
            }

            var box = new Box { X0 = float.MaxValue, Y0 = float.MaxValue, Z0 = float.MaxValue, X1 = float.MinValue, Y1 = float.MinValue, Z1 = float.MinValue };
            for (var i = 0; i < n; i++)
            {
                box.X0 = Math.Min(box.X0, xyz[i * 3]);
                box.X1 = Math.Max(box.X1, xyz[i * 3]);
                box.Y0 = Math.Min(box.Y0, xyz[i * 3 + 1]);
                box.Y1 = Math.Max(box.Y1, xyz[i * 3 + 1]);
                box.Z0 = Math.Min(box.Z0, xyz[i * 3 + 2]);
                box.Z1 = Math.Max(box.Z1, xyz[i * 3 + 2]);
            }

            var faces = new Dictionary<(int, int), Face>();
            for (var i = 0; i < n; i++)
            {
                float nx = normals[i * 3], ny = normals[i * 3 + 1], nz = normals[i * 3 + 2];
                var ax = Math.Abs(nx) >= Math.Abs(ny) && Math.Abs(nx) >= Math.Abs(nz) ? 0 : Math.Abs(ny) >= Math.Abs(nz) ? 1 : 2;
                var s = (ax == 0 ? nx : ax == 1 ? ny : nz) >= 0f ? 1 : -1;
                if (!faces.TryGetValue((ax, s), out var f))
                {
                    f = new Face { Axis = ax, Sign = s };
                    faces[(ax, s)] = f;
                    f.Corners = new CigaretteArt.V3[0];
                }

                var list = f.Corners.ToList();
                if (list.Count >= 4)
                {
                    return null;
                }

                f.Uvs[list.Count * 2] = uvs[i * 2];
                f.Uvs[list.Count * 2 + 1] = uvs[i * 2 + 1];
                list.Add(new CigaretteArt.V3(xyz[i * 3], xyz[i * 3 + 1], xyz[i * 3 + 2]));
                f.Corners = list.ToArray();
            }

            if (faces.Count != 6 || faces.Values.Any(f => f.Corners.Length != 4))
            {
                return null;
            }

            return (box, faces.Values.ToArray());
        }

        // --- the slots -------------------------------------------------------------------------------------------------
        /// <summary>Slot i's centre (x, y): rows front to back, each centred across.</summary>
        public static (float X, float Y) Slot(Box b, int i)
        {
            var row = 0;
            while (i >= Rows[row])
            {
                i -= Rows[row];
                row++;
            }

            var x = (b.X0 + b.X1) * 0.5f + (i - (Rows[row] - 1) * 0.5f) * Pitch;
            var y = (b.Y0 + b.Y1) * 0.5f + (row - 1) * RowPitch;
            return (x, y);
        }

        /// <summary>Where the cigarettes' filter ends are: standing on the bottom (the one to be taken stands Raise higher).</summary>
        public static float TopZ(Box b) => b.Z1 - Wall - CigaretteLength;

        public static float DrawTopZ(Box b) => TopZ(b) - Raise;

        /// <summary>The slots of the other nineteen: a pack is always shown full (Joel, 2026-11-30), whatever its resource says; the
        /// twentieth, in the draw slot, is the hands' own cigarette.</summary>
        public static int[] Others() => Enumerable.Range(0, Capacity).Where(s => s != DrawSlot).ToArray();

        // --- the meshes ------------------------------------------------------------------------------------------------
        /// <summary>The pack body: its outer walls with the box's UVs (submesh 0, the pack's own material), and the card
        /// inside, the cut rims and the collar (submesh 1, plain card). Pack frame.</summary>
        public static CigaretteArt.Mesh Body(Box b, Face[] faces)
        {
            var m = new CigaretteArt.Mesh();
            float y0 = b.Y0, y1 = b.Y1, z1 = b.Z1, zf = b.FrontZ, zb = b.HingeZ, w = Wall;
            Outer(m, faces, 1, -1, P(b.X0, y0, zf), P(b.X1, y0, zf), P(b.X1, y0, z1), P(b.X0, y0, z1));          // front
            Outer(m, faces, 1, 1, P(b.X0, y1, zb), P(b.X1, y1, zb), P(b.X1, y1, z1), P(b.X0, y1, z1));           // back
            Outer(m, faces, 0, -1, P(b.X0, y0, zf), P(b.X0, y1, zb), P(b.X0, y1, z1), P(b.X0, y0, z1));          // -x
            Outer(m, faces, 0, 1, P(b.X1, y0, zf), P(b.X1, y1, zb), P(b.X1, y1, z1), P(b.X1, y0, z1));           // +x
            Outer(m, faces, 2, 1, P(b.X0, y0, z1), P(b.X1, y0, z1), P(b.X1, y1, z1), P(b.X0, y1, z1));           // bottom

            m.NextSubmesh();
            float ix0 = b.X0 + w, ix1 = b.X1 - w, iy0 = y0 + w, iy1 = y1 - w, iz1 = z1 - w;
            float izf = b.CutZ(iy0), izb = b.CutZ(iy1);
            Card(m, P(ix0, iy0, izf), P(ix1, iy0, izf), P(ix1, iy0, iz1), P(ix0, iy0, iz1), P(0f, 1f, 0f));
            Card(m, P(ix0, iy1, izb), P(ix1, iy1, izb), P(ix1, iy1, iz1), P(ix0, iy1, iz1), P(0f, -1f, 0f));
            Card(m, P(ix0, iy0, izf), P(ix0, iy1, izb), P(ix0, iy1, iz1), P(ix0, iy0, iz1), P(1f, 0f, 0f));
            Card(m, P(ix1, iy0, izf), P(ix1, iy1, izb), P(ix1, iy1, iz1), P(ix1, iy0, iz1), P(-1f, 0f, 0f));
            Card(m, P(ix0, iy0, iz1), P(ix1, iy0, iz1), P(ix1, iy1, iz1), P(ix0, iy1, iz1), P(0f, 0f, -1f));
            Rims(m, b, -1f);
            Collar(m, b);
            return m;
        }

        /// <summary>The lid, its vertices relative to the hinge (Box.Hinge: the lid's transform sits there and turns about x).</summary>
        public static CigaretteArt.Mesh Lid(Box b, Face[] faces)
        {
            var m = new CigaretteArt.Mesh();
            float y0 = b.Y0, y1 = b.Y1, z0 = b.Z0, zf = b.FrontZ, zb = b.HingeZ, w = Wall;
            var h = b.Hinge;
            Outer(m, faces, 1, -1, P(b.X0, y0, z0), P(b.X1, y0, z0), P(b.X1, y0, zf), P(b.X0, y0, zf), h);
            Outer(m, faces, 1, 1, P(b.X0, y1, z0), P(b.X1, y1, z0), P(b.X1, y1, zb), P(b.X0, y1, zb), h);
            Outer(m, faces, 0, -1, P(b.X0, y0, z0), P(b.X0, y1, z0), P(b.X0, y1, zb), P(b.X0, y0, zf), h);
            Outer(m, faces, 0, 1, P(b.X1, y0, z0), P(b.X1, y1, z0), P(b.X1, y1, zb), P(b.X1, y0, zf), h);
            Outer(m, faces, 2, -1, P(b.X0, y0, z0), P(b.X1, y0, z0), P(b.X1, y1, z0), P(b.X0, y1, z0), h);

            m.NextSubmesh();
            float ix0 = b.X0 + w, ix1 = b.X1 - w, iy0 = y0 + w, iy1 = y1 - w, iz0 = z0 + w;
            float izf = b.CutZ(iy0), izb = b.CutZ(iy1);
            Card(m, P(ix0, iy0, iz0), P(ix1, iy0, iz0), P(ix1, iy0, izf), P(ix0, iy0, izf), P(0f, 1f, 0f), h);
            Card(m, P(ix0, iy1, iz0), P(ix1, iy1, iz0), P(ix1, iy1, izb), P(ix0, iy1, izb), P(0f, -1f, 0f), h);
            Card(m, P(ix0, iy0, iz0), P(ix0, iy1, iz0), P(ix0, iy1, izb), P(ix0, iy0, izf), P(1f, 0f, 0f), h);
            Card(m, P(ix1, iy0, iz0), P(ix1, iy1, iz0), P(ix1, iy1, izb), P(ix1, iy0, izf), P(-1f, 0f, 0f), h);
            Card(m, P(ix0, iy0, iz0), P(ix1, iy0, iz0), P(ix1, iy1, iz0), P(ix0, iy1, iz0), P(0f, 0f, 1f), h);
            Rims(m, b, 1f, h);
            return m;
        }

        private static CigaretteArt.V3 P(float x, float y, float z) => new CigaretteArt.V3(x, y, z);

        /// <summary>An outer wall piece on the source face (axis, sign): the face's own UVs at its corners.</summary>
        private static void Outer(CigaretteArt.Mesh m, Face[] faces, int axis, int sign, CigaretteArt.V3 a, CigaretteArt.V3 bb,
                                  CigaretteArt.V3 c, CigaretteArt.V3 d, CigaretteArt.V3 origin = default)
        {
            var f = faces.First(x => x.Axis == axis && x.Sign == sign);
            var n = new CigaretteArt.V3(axis == 0 ? sign : 0f, axis == 1 ? sign : 0f, axis == 2 ? sign : 0f);
            var idx = new int[4];
            var pts = new[] { a, bb, c, d };
            for (var k = 0; k < 4; k++)
            {
                var (u, v) = f.UvAt(pts[k]);
                idx[k] = m.Add(pts[k] - origin, n, u, v);
            }

            m.Quad(idx[0], idx[1], idx[2], idx[3], n);
        }

        /// <summary>A piece of plain card facing `n` (UVs: the piece's own extent, for a plain material).</summary>
        private static void Card(CigaretteArt.Mesh m, CigaretteArt.V3 a, CigaretteArt.V3 bb, CigaretteArt.V3 c, CigaretteArt.V3 d,
                                 CigaretteArt.V3 n, CigaretteArt.V3 origin = default)
        {
            var i0 = m.Add(a - origin, n, 0f, 0f);
            var i1 = m.Add(bb - origin, n, 1f, 0f);
            var i2 = m.Add(c - origin, n, 1f, 1f);
            var i3 = m.Add(d - origin, n, 0f, 1f);
            m.Quad(i0, i1, i2, i3, n);
        }

        /// <summary>The card's cut edges, a wall thick, facing along the cut's normal: up out of the body (side -1) or down out
        /// of the lid (side 1).</summary>
        private static void Rims(CigaretteArt.Mesh m, Box b, float side, CigaretteArt.V3 origin = default)
        {
            var w = Wall;
            // the cut plane's normal, pointing toward the lid (-z, tilted toward the front as the cut rises to the back)
            var slope = (b.HingeZ - b.FrontZ) / b.Depth;
            var up = new CigaretteArt.V3(0f, slope, -1f);
            var n = up * (side < 0f ? 1f : -1f);
            CigaretteArt.V3 C(float x, float y) => P(x, y, b.CutZ(y));
            Card(m, C(b.X0, b.Y0), C(b.X1, b.Y0), C(b.X1 - w, b.Y0 + w), C(b.X0 + w, b.Y0 + w), n, origin);      // front
            Card(m, C(b.X0, b.Y1), C(b.X1, b.Y1), C(b.X1 - w, b.Y1 - w), C(b.X0 + w, b.Y1 - w), n, origin);      // back
            Card(m, C(b.X0, b.Y0), C(b.X0, b.Y1), C(b.X0 + w, b.Y1 - w), C(b.X0 + w, b.Y0 + w), n, origin);      // -x
            Card(m, C(b.X1, b.Y0), C(b.X1, b.Y1), C(b.X1 - w, b.Y1 - w), C(b.X1 - w, b.Y0 + w), n, origin);      // +x
        }

        /// <summary>The collar: front and both sides, both faces of the card and its top edge.</summary>
        private static void Collar(CigaretteArt.Mesh m, Box b)
        {
            float i = CollarInset, t = CollarThick;
            float top = b.FrontZ - CollarRise, bottom = b.FrontZ + CollarDepth;
            float x0 = b.X0 + i, x1 = b.X1 - i, y0 = b.Y0 + i, yEnd = b.Y1 - i - 0.003f;
            void Sheet(CigaretteArt.V3 a, CigaretteArt.V3 bb, CigaretteArt.V3 thick, CigaretteArt.V3 outward)
            {
                var down = P(0f, 0f, bottom - top);
                Card(m, a, bb, bb + down, a + down, outward);
                Card(m, a + thick, bb + thick, bb + thick + down, a + thick + down, outward * -1f);
                Card(m, a, bb, bb + thick, a + thick, P(0f, 0f, -1f));
            }

            // the front, round the thumb cut-out: a post either side (its inner edge sloped) and the band below the body's edge
            float mid = (x0 + x1) * 0.5f, n0 = mid - NotchWidth * 0.5f, n1 = mid + NotchWidth * 0.5f, floor = b.FrontZ;
            void Front(CigaretteArt.V3 a, CigaretteArt.V3 bb, CigaretteArt.V3 c, CigaretteArt.V3 d)
            {
                var back = P(0f, t, 0f);
                Card(m, a, bb, c, d, P(0f, -1f, 0f));
                Card(m, a + back, bb + back, c + back, d + back, P(0f, 1f, 0f));
                Card(m, a, bb, bb + back, a + back, P(0f, 0f, -1f));
            }

            Front(P(x0, y0, top), P(n0, y0, top), P(n0 + NotchSlope, y0, floor), P(x0, y0, floor));
            Front(P(n1, y0, top), P(x1, y0, top), P(x1, y0, floor), P(n1 - NotchSlope, y0, floor));
            Front(P(x0, y0, floor), P(x1, y0, floor), P(x1, y0, bottom), P(x0, y0, bottom));
            Sheet(P(x0, y0, top), P(x0, yEnd, top), P(t, 0f, 0f), P(-1f, 0f, 0f));
            Sheet(P(x1, y0, top), P(x1, yEnd, top), P(-t, 0f, 0f), P(1f, 0f, 0f));
        }
    }
}
