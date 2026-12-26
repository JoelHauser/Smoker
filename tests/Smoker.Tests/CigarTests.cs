using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Smoker.Client;
using Xunit;
using Vec = Smoker.Client.CigaretteArt.V3;

namespace Smoker.Tests
{
    /// <summary>The cigars and their boxes (Cigars/): real sizes, every cigar inside the walls and clear of its neighbours, the lid
    /// swinging free of the body, a cigar lifted out touching nothing, the contents never drawn wrong whatever order things are done
    /// in, and the painted sheets there for each.</summary>
    public class CigarTests
    {
        public static IEnumerable<object[]> Designs => CigarBoxDesign.All.Select(d => new object[] { d.Id });

        private static CigarBoxDesign Of(string id) => CigarBoxDesign.All.Single(d => d.Id == id);

        [Fact]
        public void TheCigaretteProfileIsTheCigarettes()
        {
            var p = SmokableProfile.Cigarette;
            Assert.Equal(PropLayout.TipZ, p.Length);
            Assert.Equal(PropLayout.SmokeZ, p.SmokeZ, 6);
            Assert.Equal(PropLayout.Radius, p.Radius);
            Assert.Equal(TrueLength.GripZ, p.GripZ);
        }

        [Theory]
        [MemberData(nameof(Designs))]
        public void CigarsAreCigarSized(string id)
        {
            var p = Of(id).Cigar;
            Assert.InRange(p.Length, 0.10f, 0.18f);
            Assert.InRange(p.Radius, 0.007f, 0.011f);            // 35 to 55 ring gauge
            Assert.True(p.LipDepth < p.BandZ - p.MedallionHalf, "the lips are clear of the band");
            Assert.True(p.CapZ < p.BandZ - p.MedallionHalf, "so is the cap");
            Assert.True(p.GripZ > p.BandZ + p.MedallionHalf, "the fingers hold it past the band");
            var reach = CigarShape.Reach(p);
            foreach (var cut in new[] { false, true })
            {
                var m = CigarShape.Build(p, cut);
                for (var i = 0; i < m.Count; i++)
                {
                    var v = m.At(i);
                    Assert.True(Math.Sqrt(v.X * v.X + v.Y * v.Y) <= reach, "nothing sticks out past Reach");
                    Assert.InRange(v.Z, -1e-6f, p.Length + 1e-6f);
                }
            }
        }

        /// <summary>The one in the hand is three parts (a cigarette's, so it burns like one): together exactly the whole cigar, no step
        /// where the burning part starts and the leaf's map running on across it.</summary>
        [Theory]
        [MemberData(nameof(Designs))]
        public void TheHeldPartsMakeTheWholeCigar(string id)
        {
            var p = Of(id).Cigar;
            Assert.Equal(p.Length, p.BurnStart + p.BurnLength, 6);
            Assert.True(p.BurnStart > p.GripZ + 0.010f, "the fingers are off the part that burns");
            Assert.True(p.BurnStart + p.BurnLength * (1f - p.MaxBurn) > p.GripZ + 0.020f, "and the coal stays 2 cm from their middle");
            Assert.Equal(1f, p.BurnV + p.BurnVLength, 5);
            CigaretteArt.Mesh head = CigarShape.BuildHead(p, true), body = CigarShape.BuildBody(p), foot = CigarShape.BuildFoot(p);
            var middle = p.BurnStart + p.BurnLength * 0.5f;
            float R(Vec v) => (float)Math.Sqrt(v.X * v.X + v.Y * v.Y);
            var ends = Enumerable.Range(0, head.Count).Where(i => Math.Abs(head.At(i).Z - p.BurnStart) < 1e-6f).ToList();
            var starts = Enumerable.Range(0, body.Count).Where(i => Math.Abs(body.At(i).Z + middle - p.BurnStart) < 1e-6f).ToList();
            Assert.Equal(49, ends.Count);
            Assert.Equal(ends.Count, starts.Count);
            for (var i = 0; i < ends.Count; i++)
            {
                var (a, b) = (head.At(ends[i]), body.At(starts[i]));
                Assert.True(Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < 1e-6f, "no step at the joint");
                Assert.Equal(head.Uvs[ends[i] * 2], body.Uvs[starts[i] * 2], 5);
                Assert.Equal(head.Uvs[ends[i] * 2 + 1], p.BurnV + p.BurnVLength * body.Uvs[starts[i] * 2 + 1], 5);
            }

            Assert.Equal(p.Length, Enumerable.Range(0, body.Count).Max(i => body.At(i).Z) + middle, 5);
            Assert.All(Enumerable.Range(0, foot.Count), i => Assert.InRange(foot.At(i).Z, -0.0006f, 0f));
            Assert.InRange(Enumerable.Range(0, foot.Count).Max(i => R(foot.At(i))), p.Radius * 0.9f, CigarShape.Reach(p));
            foreach (var m in new[] { head, body, foot })
            {
                Assert.All(m.Uvs, x => Assert.False(float.IsNaN(x)));
                Assert.All(m.Submeshes, t => Assert.True(t.Count > 0));
            }
        }

        [Fact]
        public void AsCigarettesTheProfileChangesNothing()
        {
            var c = SmokableProfile.Cigarette;
            Assert.False(c.IsCigar);
            Assert.Equal((PropLayout.PaperStart, PropLayout.PaperLength, CigaretteBurn.MaxBurn, 1f, 0f, 1f, 0f),
                (c.BurnStart, c.BurnLength, c.MaxBurn, c.TipScale, c.BurnV, c.BurnVLength, c.AshGrowth));
        }

        /// <summary>The cigar the hands lift is the one missing from the drawn box, on top and in the middle.</summary>
        [Theory]
        [MemberData(nameof(Designs))]
        public void TheOneTakenIsTheTopMiddleOne(string id)
        {
            var d = Of(id);
            var slot = d.TakenAt(d.Capacity);
            Assert.Equal(d.Columns % 2 == 0 ? d.Pitch * -0.5f : 0f, d.Slot(slot).X, 5);      // (an even row: the left one of the two)
            var s = new CigarBoxState(d, d.Capacity);
            Assert.True(s.Free(slot));
            s.Empty(slot);
            Assert.False(s.Has(slot));
            Assert.Equal(d.Capacity - 1, s.Count);
            s.Empty(slot);
            Assert.Equal(d.Capacity - 1, s.Count);
        }

        /// <summary>A dropped cigar comes to rest on the ground, not half in it.</summary>
        [Fact]
        public void ADroppedCigarLiesOnTheGround()
        {
            var p = SmokableProfile.Robusto;
            var f = new CigaretteFlight(new UnityEngine.Vector3(0f, 1.2f, 0f), UnityEngine.Quaternion.identity, 0.09f, UnityEngine.Vector3.zero, UnityEngine.Vector3.zero, p.Radius);
            for (var i = 0; i < 600 && !f.Resting; i++)
            {
                f.Advance(1f / 60f, new Floor());
            }

            Assert.True(f.Resting);
            Assert.InRange(f.Centre.y, p.Radius - 0.0015f, p.Radius + 0.003f);
        }

        private sealed class Floor : CigaretteFlight.ICast
        {
            public bool Line(UnityEngine.Vector3 from, UnityEngine.Vector3 to, out UnityEngine.Vector3 point, out UnityEngine.Vector3 normal)
            {
                normal = UnityEngine.Vector3.up;
                point = from;
                if (from.y < 0f || to.y >= 0f)
                {
                    return false;
                }

                point = from + (to - from) * (from.y / (from.y - to.y));
                return true;
            }
        }

        [Theory]
        [MemberData(nameof(Designs))]
        public void MeshesAreSound(string id)
        {
            var d = Of(id);
            foreach (var m in new[] { CigarShape.Build(d.Cigar, false), CigarShape.Build(d.Cigar, true), CigarShape.Build(d.Cigar, false, CigarShape.BoxSides, CigarShape.BoxRings),
                         CigarBoxShape.Body(d), CigarBoxShape.Lid(d) })
            {
                Assert.All(m.Vertices.Concat(m.Normals).Concat(m.Uvs), x => Assert.True(float.IsFinite(x)));
                Assert.True(m.Count < 65535);
                foreach (var list in m.Submeshes)
                {
                    Assert.NotEmpty(list);
                    for (var k = 0; k < list.Count; k += 3)
                    {
                        Vec a = m.At(list[k]), b = m.At(list[k + 1]), c = m.At(list[k + 2]);
                        var n = Vec.Cross(b - a, c - a);
                        if (n.Length < 1e-11f)
                        {
                            continue;           // (the tip of the head comes to a point)
                        }

                        var shade = m.NormalAt(list[k]) + m.NormalAt(list[k + 1]) + m.NormalAt(list[k + 2]);
                        // (a band's cut edge is lit as the band is, square to the way it faces)
                        Assert.True(Vec.Dot(n * (1f / n.Length), shade) > -0.35f, "a triangle faces away from its own shading");
                    }
                }
            }
        }

        [Theory]
        [MemberData(nameof(Designs))]
        public void TheyLieInsideAndApart(string id)
        {
            var d = Of(id);
            var reach = CigarShape.Reach(d.Cigar);
            for (var i = 0; i < d.Capacity; i++)
            {
                var a = d.Slot(i);
                Assert.True(Math.Abs(a.X) + reach <= d.InnerWidth * 0.5f + 1e-6f, "through a side");
                Assert.True(a.Y - reach >= d.Floor - 1e-6f, "through the floor");
                Assert.True(a.Y + reach <= d.BodyHeight - d.CleatDepth, "into the shut lid");
                Assert.True(Math.Abs(a.Z) <= d.InnerLength * 0.5f && a.Z + d.Cigar.Length <= d.InnerLength * 0.5f, "through an end");
                for (var j = 0; j < i; j++)
                {
                    var b = d.Slot(j);
                    Assert.True(Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)) >= 2f * reach - 1e-6f, $"{i} into {j}");
                }
            }
        }

        private static bool InWood(CigarBoxDesign d, Vec p, float slack)
        {
            var inside = Math.Abs(p.X) < d.Width * 0.5f - slack && p.Y > slack && p.Y < d.BodyHeight - slack && Math.Abs(p.Z) < d.Length * 0.5f - slack;
            var hollow = Math.Abs(p.X) < d.InnerWidth * 0.5f + slack && p.Y > d.Floor - slack && Math.Abs(p.Z) < d.InnerLength * 0.5f + slack;
            return inside && !hollow;
        }

        private static Vec Turn(Vec p, double deg)
        {
            double c = Math.Cos(deg * Math.PI / 180), s = Math.Sin(deg * Math.PI / 180);
            return new Vec(p.X, (float)(c * p.Y - s * p.Z), (float)(s * p.Y + c * p.Z));
        }

        /// <summary>The lid from shut to as far as any goes: nothing of it passes through the walls or the clasp's pin.</summary>
        [Theory]
        [MemberData(nameof(Designs))]
        public void TheLidSwingsFree(string id)
        {
            var d = Of(id);
            var lid = CigarBoxShape.Lid(d);
            var pinY = d.BodyHeight - CigarBoxShape.PinDrop;
            for (var deg = 0f; deg <= CigarBoxDesign.LidLimit; deg += deg < 8f ? 0.1f : 2.5f)
            {
                for (var i = 0; i < lid.Count; i++)
                {
                    var p = Turn(lid.At(i), deg) + d.Hinge;
                    Assert.False(InWood(d, p, 0.0001f), $"lid in the wood at {deg:0.0} deg ({p.X * 1000:0.0}, {p.Y * 1000:0.0}, {p.Z * 1000:0.0})");
                    var pin = Math.Sqrt(p.X * p.X + (p.Y - pinY) * (p.Y - pinY)) < CigarBoxShape.PinRadius && p.Z < -d.Length * 0.5f && p.Z > -d.Length * 0.5f - CigarBoxShape.PinOut;
                    Assert.False(pin, $"the clasp through its pin at {deg:0.0} deg");
                }
            }
        }

        /// <summary>Every cigar out along its way, the ones above it gone: it touches no wood, no neighbour, nor the open lid, and moves
        /// without a jump.</summary>
        [Theory]
        [MemberData(nameof(Designs))]
        public void ACigarComesOutTouchingNothing(string id)
        {
            var d = Of(id);
            var reach = CigarShape.Reach(d.Cigar);
            for (var slot = 0; slot < d.Capacity; slot++)
            {
                var last = d.Slot(slot);
                for (var step = 0; step <= 200; step++)
                {
                    var (at, tip) = d.Extract(slot, step / 200f);
                    Assert.True((at - last).Length < 0.004f, $"slot {slot} jumps {(at - last).Length * 1000:0.0} mm at {step / 200f:0.000}");
                    last = at;
                    for (var k = 0; k <= 40; k++)
                    {
                        var middle = at + Turn(new Vec(0f, 0f, d.Cigar.Length * k / 40f), tip);
                        for (var q = 0; q < 16; q++)
                        {
                            var ang = q * Math.PI / 8;
                            var p = middle + Turn(new Vec((float)Math.Cos(ang) * reach, (float)Math.Sin(ang) * reach, 0f), tip);
                            Assert.False(InWood(d, p, 0.0001f), $"slot {slot} in the wood at {step / 200f:0.000}");
                            // the lid at LidClear: the plane of its inside, through the hinge
                            var open = Turn(p - d.Hinge, -d.LidClear);
                            Assert.False(open.Y > -d.CleatDepth && open.Y < d.LidThick && open.Z > -d.Length && open.Z < 0f, $"slot {slot} in the lid at {step / 200f:0.000}");
                        }

                        for (var other = 0; other < slot; other++)
                        {
                            var o = d.Slot(other);
                            if (middle.Z >= o.Z && middle.Z <= o.Z + d.Cigar.Length)
                            {
                                Assert.True(Math.Sqrt((middle.X - o.X) * (middle.X - o.X) + (middle.Y - o.Y) * (middle.Y - o.Y)) >= 2f * reach - 0.00005f, $"slot {slot} into {other}");
                            }
                        }
                    }
                }
            }
        }

        [Theory]
        [MemberData(nameof(Designs))]
        public void WhatIsLeftIsWhatIsShown(string id)
        {
            var d = Of(id);
            var random = new Random(7);
            var s = new CigarBoxState(d, d.Capacity);
            Assert.False(s.Take(s.Next()), "not through a shut lid");
            for (var i = 0; i < 20000; i++)
            {
                var slot = random.Next(-1, d.Capacity + 1);
                var had = s.Has(slot);
                var before = s.Count;
                switch (random.Next(4))
                {
                    case 0:
                        s.SetLid(random.Next(-20, 140));
                        Assert.InRange(s.Lid, 0f, CigarBoxDesign.LidLimit);
                        Assert.Equal(before, s.Count);
                        break;
                    case 1:
                        if (s.Take(slot))
                        {
                            Assert.True(had && s.CanReach && !s.Has(slot));
                            Assert.Equal(before - 1, s.Count);
                        }

                        break;
                    case 2:
                        if (s.PutBack(slot))
                        {
                            Assert.True(!had && s.CanReach && s.Has(slot));
                            Assert.Equal(before + 1, s.Count);
                        }

                        break;
                    default:
                        Assert.True(s.Next() < 0 ? s.Count == 0 : s.Has(s.Next()) && s.Free(s.Next()));
                        break;
                }

                var shown = Enumerable.Range(0, d.Capacity).Where(s.Has).ToList();
                Assert.Equal(s.Count, shown.Count);
                Assert.All(shown, x => Assert.True(x < d.Columns || s.Has(x - d.Columns), "one floating over an empty place"));
            }

            s.Fill(d.Capacity);
            s.SetLid(d.LidOpen);
            while (s.Next() >= 0)
            {
                Assert.True(s.Take(s.Next()));
            }

            Assert.Equal(0, s.Count);
        }

        [Theory]
        [MemberData(nameof(Designs))]
        public void TheSheetHoldsEverySide(string id)
        {
            var d = Of(id);
            var sides = d.Sides.Values.ToList();
            foreach (var a in sides)
            {
                Assert.True(a.Rect[0] >= 0f && a.Rect[1] >= 0f && a.Rect[0] + a.Rect[2] <= 1f && a.Rect[1] + a.Rect[3] <= 1f, a.Name + " off the sheet");
                Assert.All(sides.Where(b => b != a), b => Assert.True(a.Rect[0] + a.Rect[2] <= b.Rect[0] || b.Rect[0] + b.Rect[2] <= a.Rect[0] ||
                                                                       a.Rect[1] + a.Rect[3] <= b.Rect[1] || b.Rect[1] + b.Rect[3] <= a.Rect[1], $"{a.Name} over {b.Name}"));
            }

            foreach (var m in new[] { CigarBoxShape.Body(d), CigarBoxShape.Lid(d) })
            {
                Assert.All(m.Uvs, x => Assert.InRange(x, 0f, 1f));
            }

            var names = typeof(CigarBoxDesign).Assembly.GetManifestResourceNames();
            foreach (var sheet in new[] { "leaf", "trim_" + d.Cigar.Id, "box_" + d.Id })
            {
                // packed for the graphics card, every level there: Unity takes the whole chain or nothing
                foreach (var file in new[] { sheet, sheet + "_n" })
                {
                    Assert.Contains($"Smoker.Cigars.{file}.dxt.gz", names);
                    var baked = CigarLook.Unpack(file);
                    Assert.Equal(1 + (int)Math.Log(Math.Max(baked.Width, baked.Height), 2), baked.Levels);
                    Assert.Contains(baked.Blocks, b => b != 0);
                }
            }
        }

        /// <summary>The golden cigar's sheets are packed a column of blocks at a time and handed over in rows: its pattern then comes round again
        /// every 384 rows of the picture between its two collars, on every level that halves evenly.</summary>
        [Theory]
        [InlineData("leaf_gold")]
        [InlineData("leaf_gold_n")]
        public void TheGoldenWrapperIsPutBackInRows(string file)
        {
            var s = CigarLook.Unpack(file);
            Assert.Equal((1024, 2048, 12), (s.Width, s.Height, s.Levels));
            var at = 0;
            for (var level = 0; level < 3; level++)
            {
                int wide = (s.Width >> level) / 4 * 16, high = (s.Height >> level) / 4, turn = (384 >> level) / 4;
                byte[] Row(int y) => s.Blocks.Skip(at + y * wide).Take(wide).ToArray();
                Assert.NotEqual(Row(high / 2), Row(high / 2 + turn / 2));
                for (var y = high / 8; y < high / 2; y += 7)
                {
                    Assert.Equal(Row(y), Row(y + turn));
                }

                at += wide * high;
            }
        }

        /// <summary>One golden trim for every kind: whole, and small enough that a smoke waiting for it isn't held up.</summary>
        [Fact]
        public void TheGoldenTrimIsThere()
        {
            foreach (var file in new[] { "trim_gold", "trim_gold_n" })
            {
                var s = CigarLook.Unpack(file);
                Assert.Equal((1024, 512, 11), (s.Width, s.Height, s.Levels));
                Assert.Contains(s.Blocks, b => b != 0);
            }

            // (its band is drawn once, for shapes that are the same at their own sizes)
            var shapes = CigarBoxDesign.All.Select(d => d.Cigar).Distinct().ToList();
            Assert.All(shapes, p => Assert.InRange(p.MedallionHalf / p.Radius, 0.91f, 0.94f));
            Assert.All(shapes, p => Assert.InRange(p.BandHalf / p.MedallionHalf, 0.55f, 0.58f));
        }

        /// <summary>Work done ahead is handed over once, and whatever wasn't (or failed) is made when it is asked for.</summary>
        [Fact]
        public void PreparedWorkIsUsedOnceAndNeverMissed()
        {
            var made = 0;
            Prepared.Add("test_a", () => { made++; return "ahead"; });
            Prepared.Add("test_bad", () => throw new InvalidOperationException());
            Prepared.Start();
            while (Prepared.Busy)
            {
                System.Threading.Thread.Sleep(1);
            }

            Assert.Equal(1, made);
            Assert.Equal("ahead", Prepared.Take("test_a", () => "now"));
            Assert.Equal("now", Prepared.Take("test_a", () => "now"));
            Assert.Equal("now", Prepared.Take("test_bad", () => "now"));
            Assert.Equal("now", Prepared.Take("test_nobody", () => "now"));
            Prepared.Add("test_a", () => { made++; return "again"; });
            Prepared.Start();
            Assert.False(Prepared.Busy);
            Assert.Equal(1, made);
        }

        /// <summary>A box empties as a pack does: one fewer each smoke, those left where they lay, the one taken always lying on something and free.</summary>
        [Theory]
        [MemberData(nameof(Designs))]
        public void TheBoxEmptiesOneASmoke(string id)
        {
            var d = Of(id);
            HashSet<int> before = null;
            for (var left = d.Capacity; left > 0; left--)
            {
                var s = new CigarBoxState(d, d.Capacity);
                s.FillAround(left);
                var taken = d.TakenAt(left);
                Assert.Equal(left, s.Count);
                Assert.True(s.Has(taken) && s.Free(taken), "the hand can take it");
                Assert.True(taken < d.Columns || s.Has(taken - d.Columns), "it lies on one, not in the air");
                s.Empty(taken);
                var others = Enumerable.Range(0, d.Capacity).Where(s.Has).ToHashSet();
                Assert.Equal(left - 1, others.Count);
                Assert.All(others.Where(i => i >= d.Columns), i => Assert.True(s.Has(i - d.Columns)));
                if (before != null)
                {
                    Assert.True(others.Except(before).Count() <= 1, "nothing moves but the one lying ready");
                }

                before = others;
            }

            Assert.Equal(d.Capacity, d.Shown(20));
            Assert.Equal(d.Capacity - 1, d.Shown(19));
            Assert.Equal(1, d.Shown(1));
            Assert.Equal(0, d.Shown(0));
        }

        /// <summary>A cigar's foot catches bit by bit: nothing shows before, one side first, never a jump, and in the end what a cigarette's is.</summary>
        private const float Fresh = 0.45f;      // the ash of the light, in the burning end's mm

        [Fact]
        public void TheFootCatchesGradually()
        {
            const int seed = 611;
            CigaretteArt.Mesh[] At(float share, float settled = 0f)
            {
                var l = settled < 1f ? new CigarLight(share, 0.75f, seed, settled) : (CigarLight?)null;
                return new[] { CigaretteArt.BurnChar(0f, seed, null, true, l, true), CigaretteArt.BurnCoal(0f, seed, null, true, l, true), CigaretteArt.BurnAsh(0f, Fresh, 0f, 0.6f, seed, 1, null, true, l, true) };
            }

            foreach (var m in At(0f))
            {
                Assert.All(Enumerable.Range(0, m.Count), i => Assert.True(m.At(i).Z < 0f, "all of it behind the foot"));
            }

            Assert.All(At(0f)[1].Glows, g => Assert.Equal(0f, g));
            var early = new CigarLight(CigarLight.Toasted, 0.75f, seed);
            Assert.True(early.Coal(0.75f) > 0.99f && early.Coal(0.25f) < 0.01f, "the flame's side first");
            Assert.True(early.Middle < 0.01f);

            // the light-up's times: warmed 2.5 s, three draws of 0.5, 0.55 and 0.85 s with rests between
            float share = 0f, t = 0f, full = -1f;
            var last = At(0f);
            for (; t < 12f && full < 0f; t += 0.05f)
            {
                var draw = t > 2.55f && t < 3.05f || t > 3.55f && t < 4.1f || t > 4.6f && t < 5.45f;
                share = CigarLight.Next(share, 0.05f, draw, t > 2.55f);
                full = share >= 1f ? t : full;
                var now = At(share);
                for (var k = 0; k < 3; k++)
                {
                    Assert.All(now[k].Vertices.Concat(now[k].Normals), x => Assert.False(float.IsNaN(x) || float.IsInfinity(x)));
                    var most = Enumerable.Range(0, now[k].Count).Max(i => (now[k].At(i) - last[k].At(i)).Length);
                    Assert.True(most < 0.0009f, $"mesh {k} jumps {most * 1000f:0.00} mm at {t:0.00} s (share {share:0.00})");
                }

                last = now;
            }

            Assert.InRange(full, 5f, 11f);

            // then the ash, over a minute: no step in it either
            for (var settled = 0f; settled < 1.02f; settled += 0.01f)
            {
                var now = At(1f, settled);
                for (var k = 0; k < 3; k++)
                {
                    var most = Enumerable.Range(0, now[k].Count).Max(i => (now[k].At(i) - last[k].At(i)).Length);
                    Assert.True(most < 0.0002f, $"mesh {k} jumps {most * 1000f:0.00} mm as the ash settles ({settled:0.00})");
                }

                last = now;
            }
        }

        /// <summary>Joel 2026-12-26: "the initial ash still appears to grow when lighting, each puff creates it to grow even further". While it is
        /// lit there is no ash and the leaf stays where it is; what covers the foot after comes with time, not with a puff.</summary>
        [Fact]
        public void NoAshWhileACigarIsLit()
        {
            for (var share = 0f; share <= 1.001f; share += 0.05f)
            {
                var l = new CigarLight(share, 0.75f, 611);
                Assert.Equal(0f, l.Out);
                Assert.Equal(0f, l.Middle);
                var ash = CigaretteArt.BurnAsh(0f, Fresh, 0f, 0.6f, 611, 1, null, true, l, true);
                Assert.All(Enumerable.Range(0, ash.Count), i => Assert.True(ash.At(i).Z < 0f, $"ash shows at share {share:0.00}"));
            }

            Assert.InRange(CigarLight.SettleTime(600f), 45f, 75f);
            Assert.InRange(CigarLight.SettleTime(60f), 5f, 10f);
        }

        /// <summary>The box's lid moves through its keys in one go; the pack's, without the mark, stops at each as it always did.</summary>
        [Fact]
        public void ALidThatFlowsNeverStopsOnItsWay()
        {
            const string keys = "=1:0,1.2:10,1.4:40,1.6:75,1.8:100,2:105,3:105,3.2:60,3.4:0";
            var flows = ToolTimeline.Parse("PackLid.rx~" + keys);
            var stops = ToolTimeline.Parse("PackLid.rx" + keys);
            float Speed(ToolTimeline t, float at) => (t.At("PackLid.rx", at + 0.001f) - t.At("PackLid.rx", at - 0.001f)) / 0.002f;
            Assert.True(flows.Has("PackLid.rx"));
            foreach (var (t, v) in new[] { (1f, 0f), (1.4f, 40f), (1.8f, 100f), (2.5f, 105f), (3.4f, 0f), (9f, 0f) })
            {
                Assert.Equal(v, flows.At("PackLid.rx", t), 2);
            }

            foreach (var t in new[] { 1.2f, 1.4f, 1.6f, 1.8f })
            {
                Assert.True(Speed(flows, t) > 30f, $"it stops at {t}");
                Assert.InRange(Speed(stops, t), -3f, 3f);
            }

            for (var t = 1f; t < 2f; t += 0.01f)
            {
                Assert.True(flows.At("PackLid.rx", t + 0.01f) >= flows.At("PackLid.rx", t) - 1e-3f, "it goes back");
            }
        }

        /// <summary>Joel 2026-12-26: "the 'ash' grows as the pmc is lighting it". What burns takes the leaf's place: the cigar's end stays where it
        /// was within a millimetre and a half, whatever part of it is alight, and never opens a gap behind the leaf.</summary>
        [Fact]
        public void ACigarGetsNoLongerWhileItIsLit()
        {
            foreach (var p in new[] { SmokableProfile.Robusto, SmokableProfile.Panetela })
            {
                var k = p.TipScale;
                for (var seed = 101; seed < 900; seed += 133)
                {
                    for (var share = 0.02f; share <= 2.001f; share += 0.02f)        // (past 1: the ash settling)
                    {
                        var l = share < 1.999f ? new CigarLight(Math.Min(1f, share), 0.75f, seed, Math.Max(0f, share - 1f)) : (CigarLight?)null;
                        var ash = Fresh / (PropLayout.AshLength * 1000f);
                        var leafEnd = -CigaretteBurn.LightTakes(k, ash, l?.Out ?? 1f, 0f) * 1000f;        // from the unlit foot, mm
                        var most = 0f;
                        foreach (var m in new[] { CigaretteArt.BurnChar(0f, seed, null, true, l, true), CigaretteArt.BurnCoal(0f, seed, null, true, l, true),
                                                  CigaretteArt.BurnAsh(0f, Fresh, 0f, 0.6f, seed, 1, null, true, l, true) })
                        {
                            most = Math.Max(most, Enumerable.Range(0, m.Count).Max(i => leafEnd + m.At(i).Z * k * 1000f));
                        }

                        Assert.True(most < 1.9f, $"{p.Id} seed {seed} share {share:0.00}: {most:0.0} mm past the foot");
                        if (share >= 0.98f)
                        {
                            Assert.InRange(most, 0f, 1.9f);
                        }
                    }
                }

                Assert.Equal(0f, CigaretteBurn.LightTakes(k, 0.35f, 1f, 1f));       // (the butt is as long as before)
            }
        }

        [Fact]
        public void ACigarLastsLongerThanACigarette() =>
            Assert.True(SmokerPlugin.DefaultCigarMinutes * 60f >= 2f * SmokerPlugin.DefaultSmokeSeconds);
    }
}
