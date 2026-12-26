using System;
using System.Collections.Generic;

namespace Smoker.Client
{
    using Vec = CigaretteArt.V3;

    /// <summary>A cigar box's two meshes from its design: the body (walls, rim, inside, the hinge's cloth, the clasp's pin) in the box's
    /// frame, and the lid (panel, the inner panel that seats inside the rim, the clasp's fork) about its hinge line. Every edge that
    /// catches light is bevelled, shaded round. No Unity calls.</summary>
    internal static class CigarBoxShape
    {
        /// <summary>The clasp: a brass fork on the lid that comes down either side of a pin in the front wall, so it lifts straight off.</summary>
        public const float ForkWidth = 0.011f, ForkDrop = 0.0075f, ForkThick = 0.0007f, PinRadius = 0.0016f, PinOut = 0.0014f, PinDrop = 0.0052f;
        public const float HingeRadius = 0.0008f;

        public static CigaretteArt.Mesh Body(CigarBoxDesign d)
        {
            var m = new CigaretteArt.Mesh();
            var s = d.Sides;
            float w = d.Width * 0.5f, l = d.Length * 0.5f, h = d.BodyHeight, iw = d.InnerWidth * 0.5f, il = d.InnerLength * 0.5f, b = d.Bevel;
            Panel(m, new Vec(-w, 0f, -l), new Vec(w, h, l), b, new[] { s["Left"], s["Right"], s["Bottom"], null, s["Front"], s["Back"] });

            // the rim, round the opening
            var up = new Vec(0f, 1f, 0f);
            Vec[] outer = { new Vec(-w + b, h, -l + b), new Vec(w - b, h, -l + b), new Vec(w - b, h, l - b), new Vec(-w + b, h, l - b) };
            Vec[] inner = { new Vec(-iw, h, -il), new Vec(iw, h, -il), new Vec(iw, h, il), new Vec(-iw, h, il) };
            for (var i = 0; i < 4; i++)
            {
                var j = (i + 1) % 4;
                Quad(m, s["Rim"], up, outer[i], outer[j], inner[j], inner[i]);
            }

            // the inside
            float f = d.Floor;
            Vec P(float x, float y, float z) => new Vec(x, y, z);
            Quad(m, s["Floor"], up, P(-iw, f, -il), P(iw, f, -il), P(iw, f, il), P(-iw, f, il));
            Quad(m, s["InFront"], P(0f, 0f, 1f), P(-iw, f, -il), P(iw, f, -il), P(iw, h, -il), P(-iw, h, -il));
            Quad(m, s["InBack"], P(0f, 0f, -1f), P(-iw, f, il), P(iw, f, il), P(iw, h, il), P(-iw, h, il));
            Quad(m, s["InLeft"], P(1f, 0f, 0f), P(-iw, f, -il), P(-iw, f, il), P(-iw, h, il), P(-iw, h, -il));
            Quad(m, s["InRight"], P(-1f, 0f, 0f), P(iw, f, -il), P(iw, f, il), P(iw, h, il), P(iw, h, -il));

            HingeCloth(m, d);
            Pin(m, d);
            return m;
        }

        /// <summary>The lid about its hinge line (as it lies shut).</summary>
        public static CigaretteArt.Mesh Lid(CigarBoxDesign d)
        {
            var m = new CigaretteArt.Mesh();
            var s = d.Sides;
            float w = d.Width * 0.5f, l = d.Length * 0.5f, h = d.BodyHeight, t = d.LidThick;
            Panel(m, new Vec(-w, h, -l), new Vec(w, h + t, l), d.Bevel, new[] { s["LidLeft"], s["LidRight"], s["LidInside"], s["LidTop"], s["LidFront"], s["LidBack"] });

            // the inner panel: all of it painted as part of the lid's inside
            float cw = d.InnerWidth * 0.5f - d.CleatGap, cl = d.InnerLength * 0.5f - d.CleatGap;
            var inside = s["LidInside"];
            Panel(m, new Vec(-cw, h - d.CleatDepth, -cl), new Vec(cw, h, cl), 0.0005f, new[] { inside, inside, inside, null, inside, inside });

            // the fork, hanging over the front wall
            var metal = s["Metal"];
            float z1 = -l - 0.00012f, z0 = z1 - ForkThick, top = h + t * 0.72f, half = ForkWidth * 0.5f, prong = PinRadius + 0.0006f;
            var split = h - PinDrop + PinRadius + 0.0008f;
            var sides = new[] { metal, metal, metal, metal, metal, metal };
            Panel(m, new Vec(-half, split, z0), new Vec(half, top, z1), 0.0002f, sides);
            Panel(m, new Vec(-half, h - ForkDrop, z0), new Vec(-prong, split, z1), 0.0002f, sides);
            Panel(m, new Vec(prong, h - ForkDrop, z0), new Vec(half, split, z1), 0.0002f, sides);

            var hinge = d.Hinge;
            for (var i = 0; i < m.Count; i++)
            {
                m.Vertices[i * 3] -= hinge.X;
                m.Vertices[i * 3 + 1] -= hinge.Y;
                m.Vertices[i * 3 + 2] -= hinge.Z;
            }

            return m;
        }

        /// <summary>The shut box in one piece as a pack lies (PackLayout.Frame): the lid is its front (-y, what the icon and the inspect
        /// window look at), its picture's top to the pack's lid end (-z), on the plane y = `y`.</summary>
        public static CigaretteArt.Mesh AsPack(CigarBoxDesign d, float x, float y, float z)
        {
            var m = new CigaretteArt.Mesh();
            foreach (var (part, by) in new[] { (Body(d), new Vec(0f, 0f, 0f)), (Lid(d), d.Hinge) })
            {
                var first = m.Count;
                for (var i = 0; i < part.Count; i++)
                {
                    var p = part.At(i) + by;
                    m.Add(new Vec(x + p.X, y + d.Height - p.Y, z - p.Z),
                        new Vec(part.NormalAt(i).X, -part.NormalAt(i).Y, -part.NormalAt(i).Z), part.Uvs[i * 2], part.Uvs[i * 2 + 1]);
                }

                foreach (var i in part.Submeshes[0])
                {
                    m.Submeshes[0].Add(first + i);
                }
            }

            return m;
        }

        private static void Quad(CigaretteArt.Mesh m, CigarBoxDesign.Side side, Vec n, Vec a, Vec b, Vec c, Vec e)
        {
            int A(Vec p)
            {
                var (u, v) = side.At(p);
                return m.Add(p, n, u, v);
            }

            m.Quad(A(a), A(b), A(c), A(e), n);
        }

        /// <summary>A block with its edges bevelled by `b`, the bevels shaded from one side's normal to the other's. Sides: -x, +x, -y, +y,
        /// -z, +z; a null one is left out (its bevels are still drawn). A bevel is painted from the first of its two sides there is.</summary>
        private static void Panel(CigaretteArt.Mesh m, Vec lo, Vec hi, float b, CigarBoxDesign.Side[] sides)
        {
            float Lo(int axis) => axis == 0 ? lo.X : axis == 1 ? lo.Y : lo.Z;
            float Hi(int axis) => axis == 0 ? hi.X : axis == 1 ? hi.Y : hi.Z;
            Vec Unit(int axis, int sign) => new Vec(axis == 0 ? sign : 0f, axis == 1 ? sign : 0f, axis == 2 ? sign : 0f);

            // the corner of side `axis` toward the corner (sx, sy, sz): on that side's plane, in from the other two by the bevel
            Vec Corner(int axis, int[] sign)
            {
                var c = new float[3];
                for (var k = 0; k < 3; k++)
                {
                    var at = sign[k] < 0 ? Lo(k) : Hi(k);
                    c[k] = k == axis ? at : at - sign[k] * b;
                }

                return new Vec(c[0], c[1], c[2]);
            }

            int Vertex(Vec p, Vec n, CigarBoxDesign.Side side)
            {
                var (u, v) = side.At(p);
                return m.Add(p, n, u, v);
            }

            CigarBoxDesign.Side SideOf(int axis, int sign) => sides[axis * 2 + (sign > 0 ? 1 : 0)];

            for (var axis = 0; axis < 3; axis++)
            {
                int p = (axis + 1) % 3, q = (axis + 2) % 3;
                foreach (var sign in new[] { -1, 1 })
                {
                    var side = SideOf(axis, sign);
                    if (side != null)
                    {
                        var n = Unit(axis, sign);
                        var at = new int[4];
                        for (var c = 0; c < 4; c++)
                        {
                            var s = new int[3];
                            s[axis] = sign;
                            s[p] = c == 0 || c == 3 ? -1 : 1;
                            s[q] = c < 2 ? -1 : 1;
                            at[c] = Vertex(Corner(axis, s), n, side);
                        }

                        m.Quad(at[0], at[1], at[2], at[3], n);
                    }

                    // the bevels along q between this side and the ones at either end of p
                    foreach (var other in new[] { -1, 1 })
                    {
                        var paint = SideOf(axis, sign) ?? SideOf(p, other);
                        if (paint == null)
                        {
                            continue;
                        }

                        Vec n0 = Unit(axis, sign), n1 = Unit(p, other);
                        var s0 = new int[3];
                        s0[axis] = sign;
                        s0[p] = other;
                        s0[q] = -1;
                        var s1 = (int[])s0.Clone();
                        s1[q] = 1;
                        m.Quad(Vertex(Corner(axis, s0), n0, paint), Vertex(Corner(axis, s1), n0, paint), Vertex(Corner(p, s1), n1, paint),
                            Vertex(Corner(p, s0), n1, paint), n0 + n1);
                    }
                }
            }

            for (var c = 0; c < 8; c++)
            {
                int[] s = { (c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1 };
                var paint = SideOf(2, s[2]) ?? SideOf(0, s[0]);
                Vec nx = Unit(0, s[0]), ny = Unit(1, s[1]), nz = Unit(2, s[2]);
                m.Tri(Vertex(Corner(0, s), nx, paint), Vertex(Corner(1, s), ny, paint), Vertex(Corner(2, s), nz, paint), nx + ny + nz);
            }
        }

        /// <summary>The cloth over the back edge, where body and lid meet: a thin roll about the hinge line itself, so it covers the seam
        /// at every lid angle.</summary>
        private static void HingeCloth(CigaretteArt.Mesh m, CigarBoxDesign d)
        {
            const int sides = 12;
            var side = d.Sides["Hinge"];
            var h = d.Hinge;
            var x = d.Width * 0.5f - d.Bevel - 0.0004f;
            var rows = new List<(int A, int B)>();
            for (var j = 0; j <= sides; j++)
            {
                var ang = j * 2.0 * Math.PI / sides;
                var n = new Vec(0f, (float)Math.Cos(ang), (float)Math.Sin(ang));
                var v = side.Rect[1] + side.Rect[3] * j / sides;
                rows.Add((m.Add(new Vec(-x, h.Y + n.Y * HingeRadius, h.Z + n.Z * HingeRadius), n, side.Rect[0], v),
                          m.Add(new Vec(x, h.Y + n.Y * HingeRadius, h.Z + n.Z * HingeRadius), n, side.Rect[0] + side.Rect[2], v)));
            }

            for (var j = 0; j < sides; j++)
            {
                m.Quad(rows[j].A, rows[j].B, rows[j + 1].B, rows[j + 1].A);
            }

            foreach (var end in new[] { -1, 1 })
            {
                var n = new Vec(end, 0f, 0f);
                var c = m.Add(new Vec(x * end, h.Y, h.Z), n, side.Rect[0], side.Rect[1]);
                for (var j = 0; j < sides; j++)
                {
                    var a = m.At(end < 0 ? rows[j].A : rows[j].B);
                    var b = m.At(end < 0 ? rows[j + 1].A : rows[j + 1].B);
                    m.Tri(c, m.Add(a, n, side.Rect[0], side.Rect[1]), m.Add(b, n, side.Rect[0], side.Rect[1]), n);
                }
            }
        }

        /// <summary>The clasp's pin: a small brass dome on the front wall.</summary>
        private static void Pin(CigaretteArt.Mesh m, CigarBoxDesign d)
        {
            const int sides = 16, rings = 4;
            var metal = d.Sides["Metal"];
            var at = new Vec(0f, d.BodyHeight - PinDrop, -d.Length * 0.5f);
            var last = new int[sides + 1];
            for (var i = 0; i <= rings; i++)
            {
                var e = i * 0.5 * Math.PI / rings;
                var row = new int[sides + 1];
                for (var j = 0; j <= sides; j++)
                {
                    var ang = j * 2.0 * Math.PI / sides;
                    float x = (float)(Math.Cos(ang) * Math.Cos(e)), y = (float)(Math.Sin(ang) * Math.Cos(e)), z = (float)Math.Sin(e);
                    var p = at + new Vec(x * PinRadius, y * PinRadius, -z * PinOut);
                    var (u, v) = metal.At(p);
                    row[j] = m.Add(p, new Vec(x, y, -z), u, v);
                }

                for (var j = 0; i > 0 && j < sides; j++)
                {
                    m.Quad(last[j], last[j + 1], row[j + 1], row[j]);
                }

                last = row;
            }
        }
    }
}
