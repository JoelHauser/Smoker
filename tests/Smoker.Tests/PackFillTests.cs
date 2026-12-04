using System;
using System.Collections.Generic;
using System.Linq;
using Smoker.Client;
using UnityEngine;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The pack's contents follow its real resource (PackFill), its crumple keeps the pack whole and its art where it was
    /// (PackCrush), and the thrown empty pack lands and lies still (PackFlight).</summary>
    public class PackFillTests
    {
        private static PackShape.Box Box() =>
            new PackShape.Box { X0 = -PackLayout.HalfWidth, X1 = PackLayout.HalfWidth, Y0 = 0f, Y1 = PackLayout.Thickness, Z0 = -PackLayout.HalfHeight, Z1 = PackLayout.HalfHeight };

        // --- the count ----------------------------------------------------------------------------------------------------------

        [Theory]
        [InlineData(20f, 20)]
        [InlineData(1f, 1)]
        [InlineData(2f, 2)]
        [InlineData(0f, 0)]
        [InlineData(-1f, 0)]
        [InlineData(3.4f, 4)]       // a part cigarette is smoked as one (SmokePatch.OneCigarette): drawn as one
        [InlineData(0.4f, 1)]       // ... and it is the last
        public void LeftCountsTheOneAboutToBeTaken(float hp, int left)
        {
            Assert.Equal(left, PackFill.Left(hp));
        }

        [Fact]
        public void TheCountHoldsThroughTheWholeSmoke()
        {
            // a smoke drains k to k - (1 - margin) over the use, the game floors it to k - 1 at its end: the count is k all through it
            // (so a model made again mid-smoke shows what it showed at the start) and k - 1 for the next one
            for (var k = 1; k <= 25; k++)
            {
                for (var u = 0f; u <= 1f; u += 0.01f)
                {
                    Assert.Equal(k, PackFill.Left(k - u * (1f - SmokePatch.Margin)));
                }

                Assert.Equal(k - 1, PackFill.Left(k - 1));
            }
        }

        [Fact]
        public void OnlyTheLastIsTheLast()
        {
            Assert.True(PackFill.IsLast(PackFill.Left(1f)));
            Assert.True(PackFill.IsLast(PackFill.Left(0.6f)));
            Assert.False(PackFill.IsLast(PackFill.Left(2f)));
            Assert.False(PackFill.IsLast(PackFill.Left(1.5f)));       // 2: the part one and the last whole one
            Assert.False(PackFill.IsLast(0));
        }

        [Theory]
        [InlineData(20, 19)]
        [InlineData(10, 9)]
        [InlineData(2, 1)]
        [InlineData(1, 0)]
        [InlineData(0, 0)]
        [InlineData(25, 19)]        // a 25 pack shows twenty until fewer are left
        [InlineData(100, 19)]
        public void OthersNeverOutnumberTheRealOnes(int left, int others)
        {
            Assert.Equal(others, PackFill.Others(left));
            Assert.Equal(others, PackFill.Kept(Box(), left).Length);
            Assert.Equal(others, PackFill.Arrange(Box(), left).Length);
        }

        // --- the arrangement ----------------------------------------------------------------------------------------------------

        [Fact]
        public void EachSmokeTakesOneAndTheRestStayPut()
        {
            var b = Box();
            Assert.Equal(19, PackFill.KeepOrder(b).Distinct().Count());
            Assert.DoesNotContain(PackShape.DrawSlot, PackFill.KeepOrder(b));
            for (var left = 2; left <= 20; left++)
            {
                var now = PackFill.Kept(b, left);
                var next = PackFill.Kept(b, left - 1);
                Assert.Single(now.Except(next));
                Assert.Empty(next.Except(now));
                // and the same every time it is asked (a model made again)
                Assert.Equal(now, PackFill.Kept(b, left));
            }
        }

        [Fact]
        public void TheDrawSlotsNeighboursGoFirst()
        {
            var b = Box();
            var (dx, dy) = PackShape.Slot(b, PackShape.DrawSlot);
            var order = PackFill.KeepOrder(b).Reverse().Select(s => PackShape.Slot(b, s)).Select(p => Math.Sqrt((p.X - dx) * (p.X - dx) + (p.Y - dy) * (p.Y - dy))).ToArray();
            for (var i = 1; i < order.Length; i++)
            {
                Assert.True(order[i] >= order[i - 1] - 1e-6);
            }
        }

        /// <summary>The closest two segments come (3D).</summary>
        private static float SegDist(CigaretteArt.V3 p0, CigaretteArt.V3 p1, CigaretteArt.V3 q0, CigaretteArt.V3 q1)
        {
            var best = float.MaxValue;
            for (var i = 0; i <= 40; i++)
            {
                var a = p0 + (p1 - p0) * (i / 40f);
                for (var j = 0; j <= 40; j++)
                {
                    var d = a - (q0 + (q1 - q0) * (j / 40f));
                    best = Math.Min(best, (float)Math.Sqrt(CigaretteArt.V3.Dot(d, d)));
                }
            }

            return best;
        }

        [Fact]
        public void TheyStandInsideAndApartAtEveryCount()
        {
            var b = Box();
            var r = PropLayout.Radius;
            var L = PackShape.CigaretteLength;
            for (var seed = 0; seed < 2; seed++)
            for (var left = 1; left <= 20; left++)
            {
                var all = PackFill.Arrange(b, left, seed);
                var rest = PackFill.Taken(b, left, seed);
                var sweep = Enumerable.Range(0, 21).Select(k => PackFill.Between(rest, PackFill.Upright(b), k / 20f)).ToArray();
                foreach (var p in new[] { rest.Filter, rest.Filter + rest.Axis * L })
                {
                    Assert.InRange(p.X, b.X0 + PackShape.Wall + r - 1e-5f, b.X1 - PackShape.Wall - r + 1e-5f);
                    Assert.InRange(p.Y, b.Y0 + PackShape.Wall + r - 1e-5f, b.Y1 - PackShape.Wall - r + 1e-5f);
                }

                foreach (var c in all)
                {
                    var end = c.Filter + c.Axis * L;
                    Assert.Equal(1f, c.Axis.Length, 3);
                    // on the floor, under the lid's line, inside the walls
                    Assert.Equal(b.Z1 - PackShape.Wall, end.Z, 4);
                    Assert.True(c.Filter.Z >= PackShape.TopZ(b) - 1e-5f);
                    foreach (var p in new[] { c.Filter, end })
                    {
                        Assert.InRange(p.X, b.X0 + PackShape.Wall + r - 1e-5f, b.X1 - PackShape.Wall - r + 1e-5f);
                        Assert.InRange(p.Y, b.Y0 + PackShape.Wall + r - 1e-5f, b.Y1 - PackShape.Wall - r + 1e-5f);
                    }

                    foreach (var t in sweep)
                    {
                        Assert.True(SegDist(c.Filter, end, t.Filter, t.Filter + t.Axis * L) >= 2f * r - 1e-4f, $"{left} left: slot {c.Slot} into the one taken");
                    }
                }

                for (var i = 0; i < all.Length; i++)
                {
                    for (var j = i + 1; j < all.Length; j++)
                    {
                        var d = SegDist(all[i].Filter, all[i].Filter + all[i].Axis * L, all[j].Filter, all[j].Filter + all[j].Axis * L);
                        Assert.True(d >= 2f * r - 1e-4f, $"{left} left: slots {all[i].Slot} and {all[j].Slot} {d * 1000:0.00} mm apart; " + string.Join(" | ", all.Select(c => $"{c.Slot}: {c.Filter.X * 1000:0.0},{c.Filter.Y * 1000:0.0} ax {c.Axis.X:0.00},{c.Axis.Y:0.00}")));
                    }
                }
            }
        }

        [Fact]
        public void AFullPackStandsStraightAndAThinOneLeans()
        {
            var b = Box();
            Assert.All(PackFill.Arrange(b, 20), c => Assert.Equal(1f, c.Axis.Z, 5));
            // two left (one taken, one besides): the one besides has room and leans until it rests on something
            var lone = PackFill.Arrange(b, 2).Single();
            Assert.True(lone.Axis.Z < 0.99f, $"stands straight with the pack empty around it ({lone.Axis.Z})");
            var some = PackFill.Arrange(b, 8);
            Assert.Contains(some, c => c.Axis.Z < 0.999f);
        }

        [Fact]
        public void TheOneTakenLeansUntilTheTapsKnockItUp()
        {
            var b = Box();
            // a full pack: it stands as the clips hold it
            var full = PackFill.Taken(b, 20);
            Assert.Equal(PackFill.Upright(b).Filter.Z, full.Filter.Z, 5);
            Assert.Equal(1f, full.Axis.Z, 5);
            // the last one alone falls into a corner, one way or the other by pack, never straight up
            var a = PackFill.Taken(b, 1, 0);
            var c = PackFill.Taken(b, 1, 1);
            Assert.True(a.Axis.Z < 0.98f && c.Axis.Z < 0.98f, $"the last one stands up straight ({a.Axis.Z}, {c.Axis.Z})");
            Assert.True(a.Axis.X * c.Axis.X < 0f, "both packs lean it the same way");
            Assert.Equal(b.Z1 - PackShape.Wall, (a.Filter + a.Axis * PackShape.CigaretteLength).Z, 4);       // on the floor
            // settle 0 is the clip's own pose exactly, 1 the rest
            var clip = PackFill.Between(a, PackFill.Upright(b), 0f);
            Assert.Equal(PackFill.Upright(b).Filter.X, clip.Filter.X, 6);
            Assert.Equal(a.Filter.X, PackFill.Between(a, PackFill.Upright(b), 1f).Filter.X, 6);
        }

        // --- the crumple --------------------------------------------------------------------------------------------------------

        private static (PackShape.Box, PackShape.Face[]) Faces()
        {
            var b = Box();
            var m = PackLayout.Box(b.X0, b.X1, b.Y0, b.Y1, b.Z0, b.Z1);
            var parsed = PackShape.FromVertices(m.Vertices, m.Normals, m.Uvs);
            Assert.NotNull(parsed);
            return parsed.Value;
        }

        [Fact]
        public void TheFineMeshIsTheSameSurface()
        {
            var (b, faces) = Faces();
            var body = PackShape.Body(b, faces);
            var fine = PackCrush.Fine(body, PackCrush.OuterLevels, PackCrush.CardLevels);
            Assert.Equal(body.Submeshes.Count, fine.Submeshes.Count);
            Assert.Equal(body.Submeshes[0].Count * 256, fine.Submeshes[0].Count);
            Assert.Equal(body.Submeshes[1].Count * 16, fine.Submeshes[1].Count);
            double Area(CigaretteArt.Mesh m, int s)
            {
                var a = 0.0;
                var t = m.Submeshes[s];
                for (var i = 0; i < t.Count; i += 3)
                {
                    a += CigaretteArt.V3.Cross(m.At(t[i + 1]) - m.At(t[i]), m.At(t[i + 2]) - m.At(t[i])).Length / 2.0;
                }

                return a;
            }

            Assert.Equal(Area(body, 0), Area(fine, 0), 7);
            Assert.Equal(Area(body, 1), Area(fine, 1), 7);
            // shared corners are one vertex again (not one per triangle)
            Assert.True(fine.Count < fine.Submeshes.Sum(s => s.Count) / 3);
        }

        [Fact]
        public void TheCrumpleKeepsItsArtAndStaysWhole()
        {
            var (b, faces) = Faces();
            var fine = PackCrush.Fine(PackShape.Body(b, faces), PackCrush.OuterLevels, PackCrush.CardLevels);
            foreach (var seed in new[] { 0, 1, 12345, -77 })
            {
                var flipped = 0;
                var t = fine.Submeshes[0];
                var crushed = Enumerable.Range(0, fine.Count).Select(i => PackCrush.Crushed(fine.At(i), 1f, b, seed)).ToArray();
                Assert.All(crushed, p => Assert.True(float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z)));
                for (var i = 0; i < t.Count; i += 3)
                {
                    var n0 = CigaretteArt.V3.Cross(fine.At(t[i + 1]) - fine.At(t[i]), fine.At(t[i + 2]) - fine.At(t[i]));
                    var n1 = CigaretteArt.V3.Cross(crushed[t[i + 1]] - crushed[t[i]], crushed[t[i + 2]] - crushed[t[i]]);
                    flipped += CigaretteArt.V3.Dot(n0, n1) <= 0f ? 1 : 0;
                }

                Assert.True(flipped < t.Count / 3 / 100, $"seed {seed}: {flipped} of {t.Count / 3} triangles turned over");
                // not a scale: the side panels fold in more at the middle of their depth
                float Span(Func<CigaretteArt.V3, float> f) => crushed.Max(f) - crushed.Min(f);
                // the mouth keeps its size, the middle is squeezed in (Joel's photos)
                float Across(float z)
                {
                    var at = Enumerable.Range(0, fine.Count).Where(i => Math.Abs(fine.At(i).Z - z) < 0.003f).Select(i => crushed[i].X).ToArray();
                    return (at.Max() - at.Min()) / b.Width;
                }

                Assert.InRange(Across(-0.028f), 0.80f, 1.05f);
                Assert.InRange(Across(0.020f), 0.30f, 0.65f);
                Assert.InRange(Span(p => p.Z) / b.Height, 0.60f, 1.02f);
                var cy = (b.Y0 + b.Y1) / 2f;
                var midSide = PackCrush.Crushed(new CigaretteArt.V3(b.X1, cy, 0.01f), 1f, b, seed);
                var edgeSide = PackCrush.Crushed(new CigaretteArt.V3(b.X1, b.Y0, 0.01f), 1f, b, seed);
                Assert.True(midSide.X < edgeSide.X - 0.002f, "the side panel doesn't fold in");
            }
        }

        [Fact]
        public void NothingMovesUntilItIsSqueezedAndTheSameSeedIsTheSamePack()
        {
            var b = Box();
            var p = new CigaretteArt.V3(0.02f, 0.01f, -0.03f);
            var same = PackCrush.Crushed(p, 0f, b, 5);
            Assert.Equal(p.X, same.X);
            Assert.Equal(p.Y, same.Y);
            Assert.Equal(p.Z, same.Z);
            var a = PackCrush.Crushed(p, 0.7f, b, 5);
            PackCrush.Crushed(p, 0.7f, b, 6);
            var again = PackCrush.Crushed(p, 0.7f, b, 5);
            Assert.Equal(a.X, again.X);
            Assert.Equal(a.Z, again.Z);
            // continuous in the squeeze: no jump between frames
            var last = p;
            for (var c = 0f; c <= 1.0001f; c += 0.01f)
            {
                var q = PackCrush.Crushed(p, c, b, 5);
                Assert.True((q - last).Length < 0.0012f, $"jumps {(q - last).Length * 1000:0.00} mm at {c:0.00}");
                last = q;
            }
        }

        [Fact]
        public void BodyAndLidStayJoinedAsTheyCrush()
        {
            // the body's cut edge and the shut lid's are the same points: the same field moves them together
            var (b, faces) = Faces();
            var body = PackShape.Body(b, faces);
            var lid = PackShape.Lid(b, faces);
            var lidPts = Enumerable.Range(0, lid.Count).Select(i => lid.At(i) + b.Hinge).ToList();
            var shared = 0;
            for (var i = 0; i < body.Count; i++)
            {
                var p = body.At(i);
                var match = lidPts.FirstOrDefault(q => (q - p).Length < 1e-5f);
                if ((match - p).Length < 1e-5f)
                {
                    shared++;
                    var a = PackCrush.Crushed(p, 1f, b, 3);
                    var c = PackCrush.Crushed(match, 1f, b, 3);
                    Assert.True((a - c).Length < 1e-5f);
                }
            }

            Assert.True(shared >= 4);
        }

        [Fact]
        public void TheClipsCrumpleThePackAsTheClientDoes()
        {
            // tools/clips/packcrush.py mirrors PackCrush.Crushed (its __main__ checks the two shapes on PackDump's meshes): the numbers agree
            var dir = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "Smoker.sln")))
            {
                dir = dir.Parent;
            }

            var py = System.IO.File.ReadAllText(System.IO.Path.Combine(dir!.FullName, "tools", "clips", "packcrush.py"));
            double[] Line(string names)
            {
                var m = System.Text.RegularExpressions.Regex.Match(py, "^" + names + " = (.+)$", System.Text.RegularExpressions.RegexOptions.Multiline);
                Assert.True(m.Success, names);
                return m.Groups[1].Value.Split(',').Select(x => double.Parse(x.Trim(), System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            }

            Assert.Equal(new double[] { PackCrush.Across, PackCrush.Sides, PackCrush.Bow, PackCrush.Deep, PackCrush.Shorter, PackCrush.TowardThumb },
                         Line("ACROSS, SIDES, BOW, DEEP, SHORTER, TOWARD_THUMB"), new Close());
            Assert.Equal(new double[] { PackCrush.BendDegrees, PackCrush.TwistDegrees, PackCrush.Lean, PackCrush.Slide },
                         Line("BEND_DEGREES, TWIST_DEGREES, LEAN, SLIDE"), new Close());
            Assert.Equal(new double[] { PackCrush.GripAt, PackCrush.GripWidth }, Line("GRIP_AT, GRIP_WIDTH"), new Close());
            Assert.Equal(new double[] { PackCrush.FoldRoom }, Line("FOLD_ROOM"), new Close());
            Assert.Equal(new double[] { PackCrush.CardIn }, Line("CARD_IN"), new Close());
            Assert.Equal(new double[] { PackCrush.CreaseDepth, PackCrush.Creases }, Line("CREASE_DEPTH, CREASES"), new Close());
        }

        private sealed class Close : IEqualityComparer<double>
        {
            public bool Equals(double a, double b) => Math.Abs(a - b) < 1e-6;

            public int GetHashCode(double x) => 0;
        }

        // --- the throw ----------------------------------------------------------------------------------------------------------

        private sealed class Planes : CigaretteFlight.ICast
        {
            public readonly List<(Vector3 at, Vector3 n)> All = new();

            public bool Line(Vector3 from, Vector3 to, out Vector3 point, out Vector3 normal)
            {
                point = normal = Vector3.zero;
                var best = 2f;
                foreach (var (at, n) in All)
                {
                    float a = Vector3.Dot(from - at, n), bb = Vector3.Dot(to - at, n);
                    if (a >= 0f && bb < 0f && a / (a - bb) < best)
                    {
                        best = a / (a - bb);
                        point = from + (to - from) * best;
                        normal = n;
                    }
                }

                return best <= 1f;
            }
        }

        private static readonly Vector3 Half = new Vector3(0.012f, 0.009f, 0.040f);

        private static float Lowest(PackFlight f)
        {
            var low = float.MaxValue;
            for (var i = 0; i < 8; i++)
            {
                var c = f.Centre + f.Rotation * new Vector3((i & 1) == 0 ? -Half.x : Half.x, (i & 2) == 0 ? -Half.y : Half.y, (i & 4) == 0 ? -Half.z : Half.z);
                low = Math.Min(low, c.y);
            }

            return low;
        }

        [Fact]
        public void TheEmptyPackLandsAndLiesStill()
        {
            var w = new Planes();
            w.All.Add((Vector3.zero, Vector3.up));
            foreach (var v in new[] { new Vector3(-1.6f, 1.2f, 1.4f), new Vector3(0.4f, 0.3f, 2.5f), new Vector3(-2.5f, 2.0f, 0.5f), Vector3.zero })
            {
                for (var deg = 0; deg < 360; deg += 45)
                {
                    var q = CigaretteFlight.Turned(new Quaternion(0f, 0f, 0f, 1f), new Vector3(0.3f, 1f, 0.5f).normalized * (deg * Mathf.Deg2Rad), 1f);
                    var f = new PackFlight(new Vector3(0f, 1.3f, 0f), q, Half, v, new Vector3(300f, deg, -200f));
                    var t = 0f;
                    while (t < 8f && !f.Resting)
                    {
                        f.Advance(1f / 60f, w);
                        t += 1f / 60f;
                        Assert.True(Lowest(f) > -0.006f, $"through the floor ({Lowest(f) * 1000:0.0} mm)");
                        Assert.True(f.Centre.y < 1.3f + 0.5f, "flew up");
                    }

                    Assert.True(f.Resting, $"still moving after 8 s ({v}, {deg})");
                    Assert.InRange(Lowest(f), -0.004f, 0.004f);
                    // gone no further than a light thing of card goes
                    Assert.True(new Vector2(f.Centre.x, f.Centre.z).magnitude < 3.5f, $"slid or flew {new Vector2(f.Centre.x, f.Centre.z).magnitude:0.0} m");
                }
            }
        }

        [Fact]
        public void TheSamePathAtAnyFrameRate()
        {
            var w = new Planes();
            w.All.Add((Vector3.zero, Vector3.up));
            Vector3 Land(float dt)
            {
                var f = new PackFlight(new Vector3(0f, 1.3f, 0f), new Quaternion(0f, 0f, 0f, 1f), Half, new Vector3(-1f, 1f, 1.5f), new Vector3(200f, 0f, 100f));
                for (var t = 0f; t < 8f && !f.Resting; t += dt)
                {
                    f.Advance(dt, w);
                }

                return f.Centre;
            }

            Assert.True((Land(1f / 30f) - Land(1f / 144f)).magnitude < 0.01f);
        }

        [Fact]
        public void ABadLaunchIsHarmless()
        {
            var w = new Planes();
            w.All.Add((Vector3.zero, Vector3.up));
            var f = new PackFlight(new Vector3(0f, 1f, 0f), new Quaternion(0f, 0f, 0f, 1f), Half, new Vector3(float.NaN, 0f, 0f), new Vector3(1e9f, 0f, 0f));
            for (var t = 0f; t < 8f && !f.Resting; t += 1f / 60f)
            {
                f.Advance(1f / 60f, w);
            }

            Assert.True(f.Resting);
            Assert.True(float.IsFinite(f.Centre.x + f.Centre.y + f.Centre.z));
        }
    }
}
