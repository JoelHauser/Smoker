using System;
using System.Collections.Generic;
using System.Linq;
using Smoker.Client;
using Xunit;
using Vec = Smoker.Client.CigaretteArt.V3;

namespace Smoker.Tests
{
    /// <summary>The disposable lighter's model (LighterArt): closed, lit the right way round, inside its sheet, and where the plain one it took over
    /// from was, which the grips, the thumb on the wheel and the flame were all fitted to.</summary>
    public class LighterArtTests
    {
        private const float Mm = 0.001f, Held = 0.75f;               // (PropLayout.LighterScale: what a mm of the model is in the hand)

        public static IEnumerable<object[]> Meshes => new[] { new object[] { "case" }, new object[] { "wheel" } };

        private static CigaretteArt.Mesh Of(string part) => part == "case" ? LighterArt.Case() : LighterArt.Wheel();

        [Theory]
        [MemberData(nameof(Meshes))]
        public void ItIsClosedAndFacesOut(string part)
        {
            var m = Of(part);
            var tris = Assert.Single(m.Submeshes);
            Assert.InRange(m.Count, 100, 5000);
            var points = new Dictionary<(int, int, int), int>();
            int Point(int i)
            {
                var v = m.At(i);
                var key = ((int)Math.Round(v.X * 1e6), (int)Math.Round(v.Y * 1e6), (int)Math.Round(v.Z * 1e6));
                return points.TryGetValue(key, out var k) ? k : points[key] = points.Count;
            }

            var edges = new Dictionary<(int, int), int>();
            var volume = 0.0;
            for (var t = 0; t < tris.Count; t += 3)
            {
                Vec a = m.At(tris[t]), b = m.At(tris[t + 1]), c = m.At(tris[t + 2]);
                var n = Vec.Cross(b - a, c - a);
                volume += Vec.Dot(a, Vec.Cross(b, c)) / 6.0;
                for (var k = 0; k < 3; k++)
                {
                    var normal = m.NormalAt(tris[t + k]);
                    Assert.InRange(normal.Length, 0.99f, 1.01f);
                    Assert.True(Vec.Dot(n, normal) / n.Length > 0.05f, $"a normal points into the surface at {Show(m.At(tris[t + k]))}");
                    var edge = (Point(tris[t + k]), Point(tris[t + (k + 1) % 3]));
                    edges[edge] = edges.TryGetValue(edge, out var count) ? count + 1 : 1;
                }
            }

            Assert.True(volume > 0, "inside out");
            Assert.DoesNotContain(edges, e => !edges.TryGetValue((e.Key.Item2, e.Key.Item1), out var back) || back != e.Value);
        }

        [Fact]
        public void EveryPartIsPaintedInItsOwnPlace()
        {
            var areas = LighterArt.Areas.ToList();
            foreach (var (name, a) in areas)
            {
                Assert.True(a.X >= 8 && a.Y >= 8 && a.X + a.W <= LighterArt.SheetSize - 8 && a.Y + a.H <= LighterArt.SheetSize - 8, name);
                foreach (var (other, b) in areas.Where(o => o.Name != name))
                {
                    Assert.True(a.X + a.W + 8 <= b.X || b.X + b.W + 8 <= a.X || a.Y + a.H + 8 <= b.Y || b.Y + b.H + 8 <= a.Y, $"{name} runs into {other}");
                }
            }

            foreach (var m in new[] { LighterArt.Case(), LighterArt.Wheel() })
            {
                for (var i = 0; i < m.Count; i++)
                {
                    float u = m.Uvs[i * 2] * LighterArt.SheetSize, v = m.Uvs[i * 2 + 1] * LighterArt.SheetSize;
                    Assert.Contains(areas, a => u >= a.Area.X - 1 && u <= a.Area.X + a.Area.W + 1 && v >= a.Area.Y - 1 && v <= a.Area.Y + a.Area.H + 1);
                }
            }
        }

        [Theory]
        [InlineData("lighter")]
        [InlineData("lighter_n")]
        public void ItsSheetIsInTheDll(string file)
        {
            var s = CigarLook.Unpack(file);
            Assert.Equal((LighterArt.SheetSize, LighterArt.SheetSize, 11), (s.Width, s.Height, s.Levels));
        }

        /// <summary>Where the glove rests on it (the body, the button, the wheel's rim) it is within a fifth of a mm of the plain one.</summary>
        [Fact]
        public void TheHandMeetsItWhereItMetThePlainOne()
        {
            var plain = CigaretteArt.LighterBody();
            var now = Soup(LighterArt.Case(), default);
            var worst = new Dictionary<string, double>();
            void Meets(string what, IEnumerable<Vec> points, double most)
            {
                worst[what] = points.Max(p => now.Min(t => Distance(p, t))) * Held * 1000;
                Assert.True(worst[what] <= most, $"{what}: {worst[what]:0.000} mm off");
            }

            Meets("body", Sample(plain, 0).Where(p => p.Z > -43f * Mm), 0.10);
            Meets("button", Sample(plain, 2).Where(p => p.Z < -45f * Mm), 0.32);         // (its outer end is let down 0.4 mm for the thumb)
            Meets("hood", Sample(plain, 1).Where(p => p.X > 7f * Mm && Math.Abs(p.Y) > 6.8f * Mm && p.Z > -54f * Mm), 0.20);
            var wheel = LighterArt.Wheel();
            for (var i = 0; i < 360; i++)
            {
                // the teeth's tops stand exactly where the smooth wheel's rim was
                var turn = i * Math.PI / 180;
                var way = new Vec((float)Math.Cos(turn), 0f, (float)Math.Sin(turn));
                var reach = Enumerable.Range(0, wheel.Count).Where(k => Math.Abs(wheel.At(k).Y) > 2.5f * Mm).Max(k => Vec.Dot(wheel.At(k), way));
                Assert.InRange(reach, 4.96f * Mm, 5.001f * Mm);
            }

            Assert.All(Enumerable.Range(0, wheel.Count), k => Assert.InRange(Math.Abs(wheel.At(k).Y), 0f, 4.201f * Mm));
        }

        /// <summary>Nothing of it stands out past the plain one, into a glove or the flame, but the cheeks' tops and the axle's ends, beside the wheel, by
        /// under half a mm, and two edges by a fifth.</summary>
        [Fact]
        public void NothingStandsOutPastThePlainOne()
        {
            var at = new Vec(CigaretteArt.WheelCentre[0], CigaretteArt.WheelCentre[1], CigaretteArt.WheelCentre[2]);
            var plain = Soup(CigaretteArt.LighterBody(), default).Concat(Soup(CigaretteArt.LighterWheel(), at)).ToList();
            var outside = new List<string>();
            foreach (var (m, by) in new[] { (LighterArt.Case(), default(Vec)), (LighterArt.Wheel(), at) })
            {
                var seen = new HashSet<(float, float, float)>();
                for (var i = 0; i < m.Count; i++)
                {
                    var p = m.At(i) + by;
                    if (!seen.Add((p.X, p.Y, p.Z)) || Winding(p, plain) > 0.45)
                    {
                        continue;
                    }

                    var beside = Math.Abs(p.Y) > 4.3f * Mm && Math.Abs(p.Y) < 5.7f * Mm && p.Z < -47f * Mm && p.X < 3.5f * Mm;
                    var foot = p.Z > 54.8f * Mm;                  // (rounder than its cut-off corner was)
                    var rim = p.Z < -54f * Mm && p.X > 3.5f * Mm; // (open and upright where the plain hood was a lid with its edge cut off)
                    var past = plain.Min(t => Distance(p, t)) * Held / Mm;
                    if (past > (beside ? 0.40f : foot ? 0.22f : rim ? 0.25f : 0.05f))
                    {
                        outside.Add($"{Show(p)} by {past:0.00}");
                    }
                }
            }

            Assert.Empty(outside);
        }

        [Fact]
        public void TheFlameStillStandsOnTheJet()
        {
            var flame = PropLayout.FlamePosition;
            Assert.Equal(flame.x, LighterArt.JetTop[0] * PropLayout.LighterScale, 6f * 1e-6f);
            Assert.InRange(LighterArt.JetTop[2] * PropLayout.LighterScale - flame.z, 0f, 0.3f * Mm);
            Assert.Equal(Held, PropLayout.LighterScale);
        }

        private static string Show(Vec v) => $"({v.X / Mm:0.00}, {v.Y / Mm:0.00}, {v.Z / Mm:0.00})";

        private static List<Vec[]> Soup(CigaretteArt.Mesh m, Vec by) =>
            m.Submeshes.SelectMany(s => Enumerable.Range(0, s.Count / 3).Select(t => new[] { m.At(s[t * 3]) + by, m.At(s[t * 3 + 1]) + by, m.At(s[t * 3 + 2]) + by })).ToList();

        /// <summary>Points over a submesh, no more than 2 mm apart.</summary>
        private static IEnumerable<Vec> Sample(CigaretteArt.Mesh m, int submesh)
        {
            var s = m.Submeshes[submesh];
            for (var t = 0; t < s.Count; t += 3)
            {
                Vec a = m.At(s[t]), b = m.At(s[t + 1]) - a, c = m.At(s[t + 2]) - a;
                var n = Math.Max(1, (int)(Math.Max(b.Length, c.Length) / (4f * Mm)));
                for (var i = 0; i <= n; i++)
                {
                    for (var j = 0; i + j <= n; j++)
                    {
                        yield return a + b * (i / (float)n) + c * (j / (float)n);
                    }
                }
            }
        }

        private static double Winding(Vec p, List<Vec[]> soup)
        {
            var sum = 0.0;
            foreach (var t in soup)
            {
                Vec a = t[0] - p, b = t[1] - p, c = t[2] - p;
                double la = a.Length, lb = b.Length, lc = c.Length;
                sum += 2 * Math.Atan2(Vec.Dot(a, Vec.Cross(b, c)), la * lb * lc + Vec.Dot(a, b) * lc + Vec.Dot(b, c) * la + Vec.Dot(c, a) * lb);
            }

            return sum / (4 * Math.PI);
        }

        /// <summary>From a point to a triangle (Ericson, Real-Time Collision Detection 5.1.5).</summary>
        private static float Distance(Vec p, Vec[] t)
        {
            Vec a = t[0], b = t[1], c = t[2], ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vec.Dot(ab, ap), d2 = Vec.Dot(ac, ap);
            if (d1 <= 0 && d2 <= 0) return ap.Length;
            var bp = p - b;
            float d3 = Vec.Dot(ab, bp), d4 = Vec.Dot(ac, bp);
            if (d3 >= 0 && d4 <= d3) return bp.Length;
            var vc = d1 * d4 - d3 * d2;
            if (vc <= 0 && d1 >= 0 && d3 <= 0) return (p - (a + ab * (d1 / (d1 - d3)))).Length;
            var cp = p - c;
            float d5 = Vec.Dot(ab, cp), d6 = Vec.Dot(ac, cp);
            if (d6 >= 0 && d5 <= d6) return cp.Length;
            var vb = d5 * d2 - d1 * d6;
            if (vb <= 0 && d2 >= 0 && d6 <= 0) return (p - (a + ac * (d2 / (d2 - d6)))).Length;
            var va = d3 * d6 - d5 * d4;
            if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return (p - (b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6))))).Length;
            var k = 1f / (va + vb + vc);
            return (p - (a + ab * (vb * k) + ac * (vc * k))).Length;
        }
    }
}
