using System;
using System.Collections.Generic;

namespace Smoker.Client
{
    /// <summary>The disposable gas lighter: a see-through body with its gas in it, a pressed steel hood open at the top, a toothed wheel between
    /// two cheeks, the button, the jet. Everything is on one painted sheet (tools/art/lighter_art.py), laid out by the areas below. In the frame
    /// and within the outside of the plain one it took over from (CigaretteArt.LighterBody), which every grip and thumb was fitted to: LighterArtTests.
    /// The body is opaque: its walls, gas, tube and far side are painted. A see-through material has no place in EFT's deferred
    /// passes: no shadows, no hands' stencil (winter snow would lie on it), and the glove behind it drawn last or not at all.</summary>
    internal static class LighterArt
    {
        public const int SheetSize = 1024;
        private const float Mm = 0.001f;

        /// <summary>A part's place on the sheet, in its pixels from the bottom left.</summary>
        public readonly struct Area
        {
            public readonly float X, Y, W, H;

            public Area(float x, float y, float w, float h)
            {
                (X, Y, W, H) = (x, y, w, h);
            }

            public (float U, float V) At(float s, float t) => ((X + s * W) / SheetSize, (Y + t * H) / SheetSize);
        }

        // round the outside from the middle of the hood's side (+x) by way of +y; and up from the foot to the shoulder
        public static readonly Area Body = new Area(12, 12, 617, 803);
        public static readonly Area Foot = new Area(648, 12, 229, 118), Deck = new Area(648, 142, 229, 118);
        public static readonly Area Hood = new Area(12, 836, 545, 144);
        public static readonly Area HoodInside = new Area(648, 272, 180, 60);
        public static readonly Area Cheek = new Area(648, 344, 130, 110), CheekEdge = new Area(790, 344, 130, 16);
        public static readonly Area Button = new Area(648, 466, 148, 180), ButtonSide = new Area(648, 658, 300, 48);
        public static readonly Area Teeth = new Area(648, 718, 360, 32), File = new Area(648, 762, 360, 40);
        public static readonly Area WheelSide = new Area(890, 12, 122, 122);
        public static readonly Area Jet = new Area(890, 146, 60, 60), Brass = new Area(962, 146, 50, 60), Steel = new Area(890, 218, 60, 42);

        public static IEnumerable<(string Name, Area Area)> Areas => new[]
        {
            ("Body", Body), ("Foot", Foot), ("Deck", Deck), ("Hood", Hood), ("HoodInside", HoodInside), ("Cheek", Cheek), ("CheekEdge", CheekEdge), ("Button", Button),
            ("ButtonSide", ButtonSide), ("Teeth", Teeth), ("File", File), ("WheelSide", WheelSide), ("Jet", Jet), ("Brass", Brass), ("Steel", Steel),
        };

        // --- building ------------------------------------------------------------------------------------------

        /// <summary>A sheet of points, smooth across itself and sharp at its rims; `round`: its last column meets its first.
        /// Its front is where (next column) x (next row) points, or the other way with `flip`.</summary>
        private sealed class Patch
        {
            public readonly CigaretteArt.V3[,] P;
            public readonly (float U, float V)[,] Uv;

            public Patch(int rows, int columns)
            {
                P = new CigaretteArt.V3[rows, columns];
                Uv = new (float, float)[rows, columns];
            }

            public void Into(CigaretteArt.Mesh m, bool round, bool flip = false, bool flatColumns = false)
            {
                int rows = P.GetLength(0), columns = P.GetLength(1);
                var face = new CigaretteArt.V3[rows - 1, columns - 1];
                for (var i = 0; i + 1 < rows; i++)
                {
                    for (var j = 0; j + 1 < columns; j++)
                    {
                        // (across both diagonals: right also where one side of the quad is a point)
                        var n = CigaretteArt.V3.Cross(P[i + 1, j + 1] - P[i, j], P[i + 1, j] - P[i, j + 1]);
                        face[i, j] = flip ? n * -1f : n;
                    }
                }

                CigaretteArt.V3 Normal(int i, int j, int only)
                {
                    var sum = new CigaretteArt.V3(0f, 0f, 0f);
                    for (var a = i - 1; a <= i; a++)
                    {
                        for (var b = j - 1; b <= j; b++)
                        {
                            var c = round ? (b + columns - 1) % (columns - 1) : b;
                            if (a >= 0 && a < rows - 1 && c >= 0 && c < columns - 1 && (only < 0 || c == only))
                            {
                                sum += face[a, c];
                            }
                        }
                    }

                    return sum;
                }

                void Quad(int a, int b, int c, int d, CigaretteArt.V3 outward)
                {
                    foreach (var (p, q, r) in new[] { (a, b, c), (a, c, d) })
                    {
                        if (CigaretteArt.V3.Cross(m.At(q) - m.At(p), m.At(r) - m.At(p)).Length > 1e-11f)
                        {
                            m.Tri(p, q, r, outward);
                        }
                    }
                }

                int Add(int i, int j, int only) => m.Add(P[i, j], Normal(i, j, only), Uv[i, j].U, Uv[i, j].V);

                if (flatColumns)
                {
                    for (var j = 0; j + 1 < columns; j++)
                    {
                        var strip = new int[rows, 2];
                        for (var i = 0; i < rows; i++)
                        {
                            (strip[i, 0], strip[i, 1]) = (Add(i, j, j), Add(i, j + 1, j));
                        }

                        for (var i = 0; i + 1 < rows; i++)
                        {
                            Quad(strip[i, 0], strip[i, 1], strip[i + 1, 1], strip[i + 1, 0], face[i, j]);
                        }
                    }

                    return;
                }

                var grid = new int[rows, columns];
                for (var i = 0; i < rows; i++)
                {
                    for (var j = 0; j < columns; j++)
                    {
                        grid[i, j] = Add(i, j, -1);
                    }
                }

                for (var i = 0; i + 1 < rows; i++)
                {
                    for (var j = 0; j + 1 < columns; j++)
                    {
                        Quad(grid[i, j], grid[i, j + 1], grid[i + 1, j + 1], grid[i + 1, j], face[i, j]);
                    }
                }
            }
        }

        /// <summary>A rounded rectangle's outline drawn in by `inset`, from the middle of its +x side by way of +y (always as many points, the last
        /// on the first), with each point's share of the way round the full outline.</summary>
        private static List<(float X, float Y, float S)> Outline(float x0, float x1, float hy, float r, float inset, int arc, int along)
        {
            var full = Corners(x0, x1, hy, r, arc, along);
            var drawn = inset == 0f ? full : Corners(x0 + inset, x1 - inset, hy - inset, Math.Max(r - inset, 0.05f * Mm), arc, along);
            var length = 0f;
            var at = new float[full.Count];
            for (var i = 1; i < full.Count; i++)
            {
                length += (float)Math.Sqrt(Math.Pow(full[i].X - full[i - 1].X, 2) + Math.Pow(full[i].Y - full[i - 1].Y, 2));
                at[i] = length;
            }

            var points = new List<(float, float, float)>();
            for (var i = 0; i < full.Count; i++)
            {
                points.Add((drawn[i].X, drawn[i].Y, at[i] / length));
            }

            return points;
        }

        private static List<(float X, float Y)> Corners(float x0, float x1, float hy, float r, int arc, int along)
        {
            var points = new List<(float X, float Y)>();
            void To(float x, float y)
            {
                var (fx, fy) = points[points.Count - 1];
                for (var k = 1; k <= along; k++)
                {
                    points.Add((fx + (x - fx) * k / along, fy + (y - fy) * k / along));
                }
            }

            points.Add((x1, 0f));
            foreach (var (cx, cy, from) in new[] { (x1 - r, hy - r, 0.0), (x0 + r, hy - r, 0.5), (x0 + r, r - hy, 1.0), (x1 - r, r - hy, 1.5) })
            {
                To(cx + (float)Math.Cos(from * Math.PI) * r, cy + (float)Math.Sin(from * Math.PI) * r);
                for (var k = 1; k <= arc; k++)
                {
                    var a = (from + 0.5 * k / arc) * Math.PI;
                    points.Add((cx + (float)Math.Cos(a) * r, cy + (float)Math.Sin(a) * r));
                }
            }

            To(x1, 0f);
            return points;
        }

        private const float Low = -44f * Mm, FootAt = 56.4f * Mm;                              // the shoulder (the top is -z) and the foot
        private const float HalfX = 14.3f * Mm, HalfY = 7.35f * Mm, Corner = 5.5f * Mm;

        /// <summary>Rings of one outline, each (z, inset), as a patch: `v` gives a ring's place up its area.</summary>
        private static void Rings(CigaretteArt.Mesh m, float[] box, (float Z, float Inset)[] rings, Func<float, float, float, float> height, Func<int, float> v, Area area,
                                  bool flip, int arc, int along)
        {
            Patch p = null;
            for (var i = 0; i < rings.Length; i++)
            {
                var line = Outline(box[0], box[1], box[2], box[3], rings[i].Inset, arc, along);
                p ??= new Patch(rings.Length, line.Count);
                for (var j = 0; j < line.Count; j++)
                {
                    p.P[i, j] = new CigaretteArt.V3(line[j].X, line[j].Y, height == null ? rings[i].Z : height(line[j].X, line[j].Y, rings[i].Z));
                    p.Uv[i, j] = area.At(line[j].S, v(i));
                }
            }

            p.Into(m, true, flip);
        }

        /// <summary>A flat end inside an outline, its picture laid straight down on it.</summary>
        private static void Cap(CigaretteArt.Mesh m, float[] box, float inset, Func<float, float, float> z, Area area, bool up, int arc, int along)
        {
            var line = Outline(box[0], box[1], box[2], box[3], inset, arc, along);
            var mid = (box[0] + box[1]) / 2f;
            (float, float) Uv(float x, float y) => area.At((x - box[0]) / (box[1] - box[0]), (y + box[2]) / (2f * box[2]));
            var p = new Patch(2, line.Count);
            for (var j = 0; j < line.Count; j++)
            {
                p.P[0, j] = new CigaretteArt.V3(mid, 0f, z(mid, 0f));
                p.Uv[0, j] = Uv(mid, 0f);
                p.P[1, j] = new CigaretteArt.V3(line[j].X, line[j].Y, z(line[j].X, line[j].Y));
                p.Uv[1, j] = Uv(line[j].X, line[j].Y);
            }

            p.Into(m, true, up);
        }

        /// <summary>A turned part about the line x = cx, from its rings (z, radius): sharp where a ring is given twice.</summary>
        private static void Turned(CigaretteArt.Mesh m, float cx, (float Z, float R)[] rings, Area area, int sides)
        {
            for (int first = 0, i = 1; i <= rings.Length; i++)
            {
                if (i < rings.Length && !rings[i].Equals(rings[i - 1]))
                {
                    continue;
                }

                var p = new Patch(i - first, sides + 1);
                for (var k = first; k < i; k++)
                {
                    for (var j = 0; j <= sides; j++)
                    {
                        var a = j % sides * 2 * Math.PI / sides;
                        p.P[k - first, j] = new CigaretteArt.V3(cx + (float)Math.Cos(a) * rings[k].R, (float)Math.Sin(a) * rings[k].R, rings[k].Z);
                        p.Uv[k - first, j] = area.At(j / (float)sides, k / (rings.Length - 1f));
                    }
                }

                p.Into(m, true, true);
                first = i;
            }
        }

        // --- the parts ----------------------------------------------------------------------------------------

        private static readonly float[] BodyBox = { -HalfX, HalfX, HalfY, Corner };
        private static readonly float[] HoodBox = { 3.2f * Mm, 14f * Mm, 6.9f * Mm, 2.2f * Mm };
        private static readonly float[] ButtonBox = { -14f * Mm, -5.8f * Mm, 5.6f * Mm, 1.3f * Mm };

        public static readonly float[] JetTop = { 7.5f * Mm, 0f, -56.35f * Mm };

        /// <summary>Everything but the wheel.</summary>
        public static CigaretteArt.Mesh Case()
        {
            var m = new CigaretteArt.Mesh();
            const int arc = 9, along = 1;

            // the body: a soft shoulder, the line where the foot is welded on, a round foot
            var rings = new List<(float Z, float Inset)>();
            for (var k = 0; k <= 4; k++)
            {
                var a = k / 4.0 * Math.PI / 2;
                rings.Add((FootAt - 1.6f * Mm * (1f - (float)Math.Sin(a)), 1.6f * Mm * (1f - (float)Math.Cos(a))));
            }

            rings.Reverse();
            rings.AddRange(new[] { (49.2f * Mm, 0f), (49.05f * Mm, 0.13f * Mm), (48.9f * Mm, 0f), (-43.4f * Mm, 0f), (-43.8f * Mm, 0.18f * Mm), (Low, 0.6f * Mm) });
            rings.Sort((a, b) => b.Z.CompareTo(a.Z));
            var walls = rings.ToArray();
            Rings(m, BodyBox, walls, null, i => (FootAt - walls[i].Z) / (FootAt - Low), Body, true, arc, along);
            Cap(m, BodyBox, 1.6f * Mm, (x, y) => FootAt, Foot, true, arc, along);
            Cap(m, BodyBox, 0.6f * Mm, (x, y) => Low, Deck, false, arc, along);

            HoodInto(m);
            CheeksInto(m);
            ButtonInto(m);

            // the jet in its black collar, and the flint's tube under the wheel
            Turned(m, JetTop[0], new[]
            {
                (-47f * Mm, 0f), (-47f * Mm, 2.6f * Mm), (-47f * Mm, 2.6f * Mm), (-50.6f * Mm, 2.6f * Mm), (-51f * Mm, 2.2f * Mm), (-51f * Mm, 2.2f * Mm), (-51f * Mm, 1.25f * Mm),
                (-51f * Mm, 1.25f * Mm), (-55.3f * Mm, 1.2f * Mm), (-56.1f * Mm, 0.95f * Mm), (JetTop[2], 0.7f * Mm), (JetTop[2], 0.7f * Mm), (JetTop[2], 0f),
            }, Jet, 20);
            Turned(m, CigaretteArt.WheelCentre[0], new[]
            {
                (-43.5f * Mm, 0f), (-43.5f * Mm, 1.6f * Mm), (-43.5f * Mm, 1.6f * Mm), (-46.6f * Mm, 1.6f * Mm), (-46.8f * Mm, 1.4f * Mm), (-46.8f * Mm, 1.4f * Mm), (-46.8f * Mm, 0f),
            }, Brass, 16);
            return m;
        }

        /// <summary>The hood's rim: high round the flame, let down where the wheel throws its sparks in.</summary>
        private static float Rim(float x)
        {
            var u = Math.Max(0f, Math.Min(1f, (x / Mm - 3.6f) / 2.6f));
            return (-52.2f - 3.2f * u * u * (3f - 2f * u)) * Mm;
        }

        /// <summary>Pressed steel, 0.45 mm of it: a bead round its foot, holes in its sides (painted), the rim turned in, open above.</summary>
        private static void HoodInto(CigaretteArt.Mesh m)
        {
            const int arc = 6, along = 5;
            const float deep = -43.5f * Mm;
            var shape = new[]
            {
                (0f, 0f), (0.8f, 0f), (1.0f, 0.22f), (1.3f, 0.22f), (5f, 0.22f), (-0.35f, 0.22f), (-0.1f, 0.3f), (0f, 0.45f), (-0.1f, 0.6f), (-0.35f, 0.67f),
            };
            // (z: the first five up from its foot, the rest down from the rim)
            Patch outside = null;
            for (var i = 0; i < shape.Length; i++)
            {
                var line = Outline(HoodBox[0], HoodBox[1], HoodBox[2], HoodBox[3], shape[i].Item2 * Mm, arc, along);
                outside ??= new Patch(shape.Length, line.Count);
                for (var j = 0; j < line.Count; j++)
                {
                    var z = i < 5 ? deep - shape[i].Item1 * Mm : Rim(line[j].X) - shape[i].Item1 * Mm;
                    outside.P[i, j] = new CigaretteArt.V3(line[j].X, line[j].Y, z);
                    outside.Uv[i, j] = Hood.At(line[j].S, (deep - z) / (12f * Mm));
                }
            }

            outside.Into(m, true, true);
            var inner = Outline(HoodBox[0], HoodBox[1], HoodBox[2], HoodBox[3], 0.67f * Mm, arc, along);
            var inside = new Patch(2, inner.Count);
            for (var j = 0; j < inner.Count; j++)
            {
                inside.P[0, j] = outside.P[shape.Length - 1, j];
                inside.P[1, j] = new CigaretteArt.V3(inner[j].X, inner[j].Y, -47f * Mm);
                (inside.Uv[0, j], inside.Uv[1, j]) = (HoodInside.At(inner[j].S, 1f), HoodInside.At(inner[j].S, 0.15f));
            }

            inside.Into(m, true, true);
            Cap(m, HoodBox, 0.67f * Mm, (x, y) => -47f * Mm, new Area(HoodInside.X, HoodInside.Y, HoodInside.W, 4f), false, arc, along);
            Cap(m, HoodBox, 0f, (x, y) => deep, new Area(HoodInside.X, HoodInside.Y, HoodInside.W, 4f), true, arc, along);
        }

        /// <summary>The plates the wheel turns between, 1 mm thick: high round the axle, running down toward the button.</summary>
        private static void CheeksInto(CigaretteArt.Mesh m)
        {
            var axle = CigaretteArt.WheelCentre[0] / Mm;
            // (a corner is there twice: sharp)
            var line = new List<(float X, float Z)> { (3.4f, -43.6f), (3.4f, -51.4f), (3.4f, -51.4f) };
            for (var k = 0; k <= 12; k++)
            {
                var a = (90 + k * 9.5) * Math.PI / 180;
                line.Add((axle + (float)Math.Cos(a) * 3.1f, -48.9f - (float)Math.Sin(a) * 3.1f));
            }

            line.AddRange(new[] { (-6.0f, -45.4f), (-6.6f, -44.9f), (-6.6f, -43.6f), (-6.6f, -43.6f), (3.4f, -43.6f) });
            float cx = -1.4f, cz = -47f;
            foreach (var side in new[] { -1f, 1f })
            {
                // (in from the edge a little at each face: pressed plate, not cut card)
                foreach (var (from, to, area, face) in new[] { (0f, 0f, Cheek, 1), (0f, 0f, Cheek, -1), (0f, 0f, CheekEdge, 0) })
                {
                    var rows = face == 0 ? new[] { (-0.5f, 0.12f), (-0.38f, 0f), (0.38f, 0f), (0.5f, 0.12f) } : new[] { (0.5f * face, 99f), (0.5f * face, 0.12f) };
                    var p = new Patch(rows.Length, line.Count);
                    for (var i = 0; i < rows.Length; i++)
                    {
                        for (var j = 0; j < line.Count; j++)
                        {
                            var (x, z) = line[j];
                            float dx = cx - x, dz = cz - z, far = (float)Math.Sqrt(dx * dx + dz * dz), k = Math.Min(1f, rows[i].Item2 / far);
                            (x, z) = (x + dx * k, z + dz * k);
                            p.P[i, j] = new CigaretteArt.V3(x * Mm, (side * 4.95f + rows[i].Item1) * Mm, z * Mm);
                            p.Uv[i, j] = face == 0 ? area.At(j / (line.Count - 1f), i / 3f) : area.At((x + 6.9f) / 10.6f, (-z - 43.4f) / 9f);
                        }
                    }

                    p.Into(m, false, face > 0);
                }

                // the axle's end, just proud of the plate
                var pin = new Patch(4, 13);
                for (var j = 0; j <= 12; j++)
                {
                    var a = j % 12 * Math.PI / 6;
                    foreach (var (i, r, y) in new[] { (0, 0f, 0.4f), (1, 0.75f, 0.4f), (2, 0.65f, 0.6f), (3, 0f, 0.62f) })
                    {
                        pin.P[i, j] = new CigaretteArt.V3((axle + (float)Math.Cos(a) * r) * Mm, side * (4.95f + y) * Mm, (-51.3f + (float)Math.Sin(a) * r) * Mm);
                        pin.Uv[i, j] = Steel.At(0.5f + 0.4f * (float)Math.Cos(a) * r, 0.5f + 0.4f * (float)Math.Sin(a) * r);
                    }
                }

                pin.Into(m, true, side > 0f);
            }
        }

        /// <summary>The button's face: a shallow dish for the thumb, falling away to its outer end.</summary>
        private static float ButtonTop(float x, float y)
        {
            var u = (x / Mm + 14f) / 8.2f;
            var dish = (float)Math.Sin(Math.PI * Math.Min(1f, Math.Max(0f, (u - 0.08f) / 0.84f)));
            var end = Math.Max(0f, 0.3f - u) / 0.3f;
            return (-47.6f + 0.22f * dish + 0.5f * end * end) * Mm;
        }

        private static void ButtonInto(CigaretteArt.Mesh m)
        {
            const int arc = 5, along = 5;
            float Height(float x, float y, float z) => z >= -46f * Mm ? z : ButtonTop(x, y) + (z + 47.6f * Mm);
            var side = new[] { (-43.5f * Mm, 0f), (-46f * Mm, 0f), (-46.95f * Mm, 0f), (-47.3f * Mm, 0.1f * Mm), (-47.52f * Mm, 0.32f * Mm), (-47.6f * Mm, 0.65f * Mm) };
            Rings(m, ButtonBox, side, Height, i => i / 5f, ButtonSide, true, arc, along);
            // the face in rings toward its middle, so the dish is in it
            var insets = new[] { 0.65f, 1.4f, 2.2f, 3.0f, 3.7f };
            Patch face = null;
            for (var i = 0; i < insets.Length; i++)
            {
                var line = Outline(ButtonBox[0], ButtonBox[1], ButtonBox[2], ButtonBox[3], insets[i] * Mm, arc, along);
                face ??= new Patch(insets.Length + 1, line.Count);
                for (var j = 0; j < line.Count; j++)
                {
                    Put(i, j, line[j].X, line[j].Y);
                    Put(insets.Length, j, (ButtonBox[0] + ButtonBox[1]) / 2f, 0f);
                }
            }

            void Put(int i, int j, float x, float y)
            {
                face.P[i, j] = new CigaretteArt.V3(x, y, ButtonTop(x, y));
                face.Uv[i, j] = Button.At((x - ButtonBox[0]) / (ButtonBox[1] - ButtonBox[0]), (y + ButtonBox[2]) / (2f * ButtonBox[2]));
            }

            face.Into(m, true, true);
            Cap(m, ButtonBox, 0f, (x, y) => -43.5f * Mm, new Area(Button.X, Button.Y, 4f, 4f), true, arc, along);
        }

        public const int WheelTeeth = 32;
        public const float WheelRadius = 5.0f * Mm, WheelHalf = 4.2f * Mm;

        /// <summary>The spark wheel about its axle (along y, at the origin): two toothed rims for the thumb, the fine file that strikes the flint
        /// lower between them.</summary>
        public static CigaretteArt.Mesh Wheel()
        {
            var m = new CigaretteArt.Mesh();
            CigaretteArt.V3 At(float radius, double turn, float y) =>
                new CigaretteArt.V3((float)Math.Cos(turn) * radius * Mm, y * Mm, (float)Math.Sin(turn) * radius * Mm);

            foreach (var side in new[] { -1f, 1f })
            {
                // each tooth: up, across its top, down, across the gap
                const int per = 4;
                var count = WheelTeeth * per;
                var rows = new[] { (1.55f, -0.75f), (1.9f, 0f), (3.75f, 0f), (4.2f, -0.4f) };
                var rim = new Patch(rows.Length, count + 1);
                var faces = new[] { new Patch(2, count + 1), new Patch(2, count + 1) };
                for (var j = 0; j <= count; j++)
                {
                    var k = j % count;
                    var turn = (k / per + new[] { 0f, 0.22f, 0.5f, 0.72f }[k % per]) * 2 * Math.PI / WheelTeeth;
                    var low = k % per == 0 || k % per == 3 ? 0.38f : 0f;
                    for (var i = 0; i < rows.Length; i++)
                    {
                        rim.P[i, j] = At(5.0f - low + rows[i].Item2, turn, side * rows[i].Item1);
                        rim.Uv[i, j] = Teeth.At(j / (float)count, i / 3f);
                    }

                    for (var f = 0; f < 2; f++)
                    {
                        var edge = rim.P[f == 0 ? 3 : 0, j];
                        var y = side * (f == 0 ? 4.2f : 1.55f);
                        faces[f].P[0, j] = At(0f, turn, f == 0 ? side * 3.9f : y);
                        faces[f].P[1, j] = edge;
                        faces[f].Uv[0, j] = WheelSide.At(0.5f, 0.5f);
                        faces[f].Uv[1, j] = WheelSide.At(0.5f + edge.X / Mm / 10.2f, 0.5f + edge.Z / Mm / 10.2f);
                    }
                }

                rim.Into(m, true, side > 0f, true);
                faces[0].Into(m, true, side < 0f);
                faces[1].Into(m, true, side > 0f);
            }

            const int sides = 40;
            var file = new Patch(2, sides + 1);
            for (var j = 0; j <= sides; j++)
            {
                for (var i = 0; i < 2; i++)
                {
                    file.P[i, j] = At(4.35f, j % sides * 2 * Math.PI / sides, i == 0 ? -1.6f : 1.6f);
                    file.Uv[i, j] = File.At(j / (float)sides, i);
                }
            }

            file.Into(m, true, true);
            foreach (var end in new[] { -1f, 1f })
            {
                var p = new Patch(2, sides + 1);
                for (var j = 0; j <= sides; j++)
                {
                    var turn = j % sides * 2 * Math.PI / sides;
                    (p.P[0, j], p.P[1, j]) = (At(0f, turn, end * 1.6f), At(4.35f, turn, end * 1.6f));
                    (p.Uv[0, j], p.Uv[1, j]) = (Steel.At(0.5f, 0.5f), Steel.At(0.5f + 0.4f * (float)Math.Cos(turn), 0.5f + 0.4f * (float)Math.Sin(turn)));
                }

                p.Into(m, true, end < 0f);
            }

            return m;
        }
    }
}
