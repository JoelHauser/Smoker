using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Smoker.Client;
using Xunit;
using Vec = Smoker.Client.CigaretteArt.V3;

namespace Smoker.Tests
{
    /// <summary>How the cigars left in a box lie (CigarRest) and give as one is taken (CigarGive): nothing through anything, everything on
    /// something, the hand's room kept, looser the emptier, and the same box again a smoke later.</summary>
    public class CigarRestTests
    {
        private const float Through = 0.0003f, Floating = 0.0005f;
        private const int Seeds = 60;

        public static IEnumerable<object[]> Designs => CigarBoxDesign.All.Select(d => new object[] { d.Id });

        private static CigarBoxDesign Of(string id) => CigarBoxDesign.All.Single(d => d.Id == id);

        private static int[] Others(CigarBoxDesign d, int left) => left < 1 ? new int[0] : d.KeepOrder(d.TakenAt(left)).Take(left - 1).ToArray();

        private static (Vec A, Vec B) Line(CigarBoxDesign d, CigarRest.Lie l) => (l.Mouth, l.Mouth + l.Axis(d.Cigar.Length) * d.Cigar.Length);

        private static bool Same(CigarRest.Lie a, CigarRest.Lie b) =>
            Math.Abs(a.MouthX - b.MouthX) + Math.Abs(a.FootX - b.FootX) + Math.Abs(a.MouthY - b.MouthY) + Math.Abs(a.FootY - b.FootY) + Math.Abs(a.Z - b.Z) < 1e-5f && Math.Abs(a.Roll - b.Roll) < 0.01f;

        /// <summary>Nothing through the walls, the lid, the floor or another; every one on something either side of its middle.</summary>
        private static void Sound(CigarBoxDesign d, CigarRest.Lie[] lies, int[] slots, string what)
        {
            var r = CigarRest.Radius(d);
            var lines = slots.Select(i => Line(d, lies[i])).ToArray();
            for (var n = 0; n < slots.Length; n++)
            {
                var (a, b) = lines[n];
                var name = $"{d.Id} {what}, slot {slots[n]}";
                Assert.Equal(d.Cigar.Length, (b - a).Length, 5);
                // (the far corners of a cylinder's flat ends)
                var axis = (b - a) * (1f / d.Cigar.Length);
                float Across(float along) => r * (float)Math.Sqrt(Math.Max(0f, 1f - along * along));
                foreach (var p in new[] { a, b })
                {
                    Assert.True(Math.Abs(p.X) + Across(axis.X) <= d.InnerWidth * 0.5f + Through, $"{name}: through a side wall");
                    Assert.True(Math.Abs(p.Z) + Across(axis.Z) <= d.InnerLength * 0.5f + Through, $"{name}: through an end wall by {(Math.Abs(p.Z) + Across(axis.Z) - d.InnerLength * 0.5f) * 1000:0.00} mm");
                    Assert.True(p.Y - Across(axis.Y) >= d.Floor - Through, $"{name}: through the floor");
                    Assert.True(p.Y + Across(axis.Y) <= d.BodyHeight - d.CleatDepth + Through, $"{name}: through the shut lid");
                }

                for (var m = n + 1; m < slots.Length; m++)
                {
                    var apart = PackFill.Segments(a, b, lines[m].A, lines[m].B) - 2f * r;
                    Assert.True(apart >= -Through, $"{name}: {-apart * 1000:0.00} mm into slot {slots[m]}");
                }

                // what is under it, along it: the nearest on either side of its middle
                float front = float.MaxValue, back = float.MaxValue;
                for (var k = 0; k <= 60; k++)
                {
                    var p = a + (b - a) * (k / 60f);
                    var gap = p.Y - r - d.Floor;
                    for (var m = 0; m < slots.Length; m++)
                    {
                        if (m != n && lines[m].A.Y + lines[m].B.Y < a.Y + b.Y - 0.001f)
                        {
                            var q = lines[m].A + (lines[m].B - lines[m].A) * ((p.Z - lines[m].A.Z) / (lines[m].B.Z - lines[m].A.Z));
                            gap = Math.Min(gap, (float)Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Y - q.Y) * (p.Y - q.Y)) - 2f * r);
                        }
                    }

                    if (k <= 33) front = Math.Min(front, gap);
                    if (k >= 27) back = Math.Min(back, gap);
                }

                Assert.True(front <= Floating && back <= Floating, $"{name}: floats ({front * 1000:0.00} mm in front, {back * 1000:0.00} behind)");
            }
        }

        [Theory]
        [MemberData(nameof(Designs))]
        public void TheyLieOnSomethingAndThroughNothing(string id)
        {
            var d = Of(id);
            for (var seed = 0; seed < Seeds; seed++)
            {
                for (var left = 1; left <= d.Capacity; left++)
                {
                    var before = CigarRest.Before(d, left, seed);
                    Sound(d, before, Others(d, left).Append(d.TakenAt(left)).ToArray(), $"seed {seed}, {left} left");
                    Sound(d, CigarRest.After(d, before, left, seed), Others(d, left), $"seed {seed}, {left} left, one out");
                }
            }
        }

        [Theory]
        [MemberData(nameof(Designs))]
        public void AFullLayerLiesAsItWasPackedAndTheOneTakenInItsSlot(string id)
        {
            var d = Of(id);
            for (var seed = 0; seed < Seeds; seed++)
            {
                for (var left = 1; left <= d.Capacity; left++)
                {
                    var lies = CigarRest.Before(d, left, seed);
                    var taken = d.TakenAt(left);
                    var full = left % d.Columns == 0;
                    foreach (var i in Others(d, left).Append(taken))
                    {
                        if (i == taken || full || i / d.Columns < taken / d.Columns)
                        {
                            Assert.Equal(CigarRest.InSlot(d, i), lies[i]);
                            Assert.Equal(d.Slot(i), lies[i].Mouth);
                        }
                    }
                }
            }
        }

        /// <summary>The fingers go down either side of the one taken, and the hand is over it: no other nearer than in a full layer, none up under the hand.</summary>
        [Theory]
        [MemberData(nameof(Designs))]
        public void TheHandHasItsRoom(string id)
        {
            var d = Of(id);
            var r = CigarRest.Radius(d);
            for (var seed = 0; seed < Seeds; seed++)
            {
                for (var left = 2; left <= d.Capacity; left++)
                {
                    var lies = CigarRest.Before(d, left, seed);
                    var taken = d.TakenAt(left);
                    var at = d.Slot(taken);
                    foreach (var i in Others(d, left).Where(i => i / d.Columns == taken / d.Columns))
                    {
                        var l = lies[i];
                        var near = Math.Min(Math.Abs(l.MouthX - at.X), Math.Abs(l.FootX - at.X));
                        Assert.True(near >= d.Pitch - 1e-5f, $"{id} seed {seed}, {left} left: slot {i} {near * 1000:0.00} mm from the one taken");
                        Assert.True(Math.Sign(l.MouthX - at.X) == Math.Sign(l.FootX - at.X));
                        if (Math.Max(l.MouthY, l.FootY) > at.Y + 0.0005f)
                        {
                            Assert.True(l.Up != 0);
                            // (nearer in only the foot, a little way: checked against the glove, .work/fill/glove.py)
                            var little = l.Up > 0 && l.FootY - at.Y <= CigarRest.HandRise * 2f * r + 0.0015f;
                            Assert.True(near - r >= (little ? CigarRest.HandNear : CigarRest.HandHalf), $"{id} seed {seed}, {left} left: slot {i} is up under the hand");
                        }
                    }
                }
            }
        }

        /// <summary>How far they are from how they were packed, on average over many boxes: more in an emptier layer; not all of them, not always.</summary>
        [Theory]
        [MemberData(nameof(Designs))]
        public void TheEmptierTheLooser(string id)
        {
            var d = Of(id);
            var top = d.Capacity - d.Columns;
            foreach (var first in new[] { 0, top }.Distinct())
            {
                var loose = new List<double>();
                for (var left = first + d.Columns; left >= first + 2; left--)
                {
                    double sum = 0;
                    var n = 0;
                    for (var seed = 0; seed < 300; seed++)
                    {
                        var lies = CigarRest.Before(d, left, seed);
                        foreach (var i in Others(d, left).Where(i => i >= first))
                        {
                            var x = d.Slot(i).X;
                            sum += (Math.Abs(lies[i].MouthX - x) + Math.Abs(lies[i].FootX - x)) * 500;
                            n++;
                        }
                    }

                    loose.Add(sum / n);
                }

                Assert.Equal(0, loose[0], 6);
                for (var i = 1; i < loose.Count; i++)
                {
                    Assert.True(loose[i] >= loose[i - 1] * 0.9, $"{id} from {first}: " + string.Join(", ", loose.Select(x => x.ToString("0.0"))));
                }

                Assert.True(loose.Last() > 3, $"{id} from {first}: " + string.Join(", ", loose.Select(x => x.ToString("0.0"))));
            }

            // not every one, not every time
            var half = d.Columns / 2 + 1;
            var moved = Enumerable.Range(0, 300).Select(seed =>
            {
                var lies = CigarRest.Before(d, half, seed);
                return Others(d, half).Where(i => i < d.Columns).Count(i => !Same(lies[i], CigarRest.InSlot(d, i)));
            }).ToList();
            Assert.Contains(moved, m => m <= (half - 1) / 2);
            Assert.Contains(moved, m => m == half - 1);
        }

        /// <summary>One end up on its neighbour: sometimes, where the box is wide enough for the hand; never in a box of one layer.</summary>
        [Fact]
        public void SomeHaveAnEndUpWhereThereIsRoom()
        {
            int Up(CigarBoxDesign d, int left) => Enumerable.Range(0, 300).Count(seed => Others(d, left).Any(i => CigarRest.Before(d, left, seed)[i].Up != 0));
            Assert.All(Enumerable.Range(1, 5), left => Assert.Equal(0, Up(CigarBoxDesign.Dozor, left)));
            Assert.InRange(Up(CigarBoxDesign.Port, 7), 60, 270);
            Assert.True(Up(CigarBoxDesign.Port, 9) < Up(CigarBoxDesign.Port, 6));
            Assert.Equal(0, Up(CigarBoxDesign.Port, 10) + Up(CigarBoxDesign.Port, 14));
        }

        /// <summary>From one smoke to the next most of them lie where they lay (the rest moved while the box was carried).</summary>
        [Theory]
        [MemberData(nameof(Designs))]
        public void ASmokeLaterMostLieWhereTheyLay(string id)
        {
            var d = Of(id);
            int kept = 0, stirred = 0;
            for (var seed = 0; seed < Seeds; seed++)
            {
                for (var left = d.Capacity; left > 1; left--)
                {
                    var before = CigarRest.Before(d, left, seed);
                    var next = CigarRest.Before(d, left - 1, seed);
                    var both = Others(d, left).Intersect(Others(d, left - 1)).ToList();
                    kept += both.Count(i => Same(before[i], next[i]));
                    stirred += both.Count;
                }
            }

            Assert.True(kept > stirred * 0.6, $"{id}: only {kept} of {stirred} lie where they lay");
        }

        /// <summary>Joel: "taking cigars out of the box will move ones that probably wouldnt move". Only the one that lay against the taken one, and
        /// the one behind that: with nothing against it, it comes out and the rest lie still.</summary>
        [Theory]
        [MemberData(nameof(Designs))]
        public void OnlyWhatLayAgainstItMoves(string id)
        {
            var d = Of(id);
            int moves = 0, still = 0;
            for (var seed = 0; seed < Seeds; seed++)
            {
                for (var left = 2; left <= d.Capacity; left++)
                {
                    var before = CigarRest.Before(d, left, seed);
                    var after = CigarRest.After(d, before, left, seed);
                    var taken = d.TakenAt(left);
                    var moved = Others(d, left).Where(i => !Same(before[i], after[i])).ToList();
                    var what = $"{id} seed {seed}, {left} left";
                    Assert.True(moved.Count <= 2, what);
                    var reach = Math.Max(d.Pitch, 2f * CigarRest.Radius(d)) + 0.001f;
                    float Apart(int i, int j) => Math.Min(Math.Abs(before[i].MouthX - before[j].MouthX), Math.Abs(before[i].FootX - before[j].FootX));
                    Assert.All(moved, i => Assert.True(i / d.Columns == taken / d.Columns && (Apart(i, taken) <= reach || moved.Any(j => j != i && Apart(j, taken) <= reach && Apart(i, j) <= reach)), what));
                    if (moved.Count > 0) moves++; else still++;
                }
            }

            Assert.True(moves > 0 && still > moves * 0.7, $"{id}: {moves} moved, {still} still");
        }

        [Theory]
        [MemberData(nameof(Designs))]
        public void TheyGiveAsItIsTaken(string id)
        {
            var d = Of(id);
            for (var seed = 0; seed < 12; seed++)
            {
                for (var left = 1; left <= d.Capacity; left++)
                {
                    var what = $"seed {seed}, {left} left";
                    var others = Others(d, left);
                    var before = CigarRest.Before(d, left, seed);
                    var after = CigarRest.After(d, before, left, seed);
                    var give = new CigarGive(d, left, seed);
                    give.At(-10f);
                    Assert.All(others, i => Assert.True(Same(before[i], give.Lies[i]), $"{what}: slot {i} not where it lay"));
                    var was = (CigarRest.Lie[])give.Lies.Clone();
                    const float frame = 1f / 60f;
                    for (var t = CigarGive.Shutting; t < CigarGive.Still + 0.1f; t += frame)
                    {
                        give.At(t);
                        Sound(d, give.Lies, others, $"{what}, {t:0.00} s");
                        foreach (var i in others)
                        {
                            CigarRest.Lie a = was[i], b = give.Lies[i], o = before[i];
                            var step = Math.Max(Math.Max(Math.Abs(a.MouthX - b.MouthX), Math.Abs(a.FootX - b.FootX)), Math.Max(Math.Abs(a.MouthY - b.MouthY), Math.Abs(a.FootY - b.FootY)));
                            Assert.True(step < 0.6f * frame, $"{id} {what}, {t:0.00} s: slot {i} jumps {step * 1000:0.0} mm in a frame");
                            if (t <= CigarGive.Clear)
                            {
                                // while the hand is there: a millimetre and a few degrees, and away from the fingers
                                Assert.True(Math.Abs(b.MouthX - o.MouthX) <= 0.001f && Math.Abs(b.Roll - o.Roll) <= 4.01f);
                                Assert.True((b.MouthX - o.MouthX) * (i - d.TakenAt(left)) >= 0f);
                            }
                        }

                        was = (CigarRest.Lie[])give.Lies.Clone();
                    }

                    Assert.All(others, i => Assert.True(Same(after[i], give.Lies[i]), $"{what}: slot {i} doesn't end where it should"));
                }
            }
        }

        [Fact]
        public void TheSlideGoesALittleTooFarAndComesBack()
        {
            Assert.Equal(0f, CigarGive.Slide(CigarGive.Clear));
            Assert.Equal(1f, CigarGive.Slide(CigarGive.Still));
            Assert.Equal(1f, CigarGive.Slide(CigarGive.Still - 0.001f), 3);
            var most = Enumerable.Range(0, 100).Max(i => CigarGive.Slide(CigarGive.Clear + i * 0.01f));
            Assert.InRange(most, 1.02f, 1.08f);
            Assert.InRange(CigarGive.Slide(CigarGive.Clear + 0.35f), 0.97f, 1.08f);
        }

        /// <summary>At runs every frame while they move: nothing new from it.</summary>
        [Fact]
        public void MovingThemMakesNoGarbage()
        {
            var give = new CigarGive(CigarBoxDesign.Port, 7, 3);
            give.At(0.5f);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var i = 0; i < 500; i++)
            {
                give.At(i * 0.002f);
            }

            Assert.Equal(before, GC.GetAllocatedBytesForCurrentThread());
        }

        [Fact]
        public void TheTimelineSaysWhenItIsPulled()
        {
            var tl = ToolTimeline.Parse("Cig.out=0:0,2.7:1");
            Assert.Equal(2.7f, tl.When("Cig.out"), 4);
            Assert.Equal(float.MaxValue, tl.When("Cap.out"));
        }

        /// <summary>Not a check: with SMOKER_CIGAR_REST=file set, writes how they lie in every box at every count for six seeds, before the taken
        /// one is out and after ([slot, mouth xyz, axis xyz, roll]), for tools and pictures; beside it in motion.json how they move, for two seeds
        /// ("at": s after the pull). Does nothing otherwise.</summary>
        [Fact]
        public void Dump()
        {
            var file = Environment.GetEnvironmentVariable("SMOKER_CIGAR_REST");
            if (string.IsNullOrEmpty(file))
            {
                return;
            }

            var inv = CultureInfo.InvariantCulture;
            string Lies(CigarBoxDesign d, CigarRest.Lie[] lies, IEnumerable<int> slots) => "[" + string.Join(", ", slots.OrderBy(i => i).Select(i =>
            {
                Vec m = lies[i].Mouth, a = lies[i].Axis(d.Cigar.Length);
                return "[" + i + ", " + string.Join(", ", new[] { m.X, m.Y, m.Z, a.X, a.Y, a.Z, lies[i].Roll }.Select(v => v.ToString("0.######", inv))) + "]";
            })) + "]";
            var rows = new List<string>();
            var motion = new List<string>();
            foreach (var d in CigarBoxDesign.All)
            {
                for (var left = 1; left <= d.Capacity; left++)
                {
                    for (var seed = 0; seed < 6; seed++)
                    {
                        var before = CigarRest.Before(d, left, seed);
                        rows.Add($"{{\"box\": \"{d.Id}\", \"left\": {left}, \"seed\": {seed}, \"taken\": {d.TakenAt(left)}, \"before\": {Lies(d, before, Others(d, left).Append(d.TakenAt(left)))}, " +
                                 $"\"after\": {Lies(d, CigarRest.After(d, before, left, seed), Others(d, left))}}}");
                        if (seed < 2)
                        {
                            var give = new CigarGive(d, left, seed);
                            motion.Add($"{{\"box\": \"{d.Id}\", \"left\": {left}, \"seed\": {seed}, \"frames\": [" + string.Join(", ", Enumerable.Range(-8, 53).Select(f =>
                            {
                                give.At(f / 30f);
                                return $"{{\"at\": {(f / 30f).ToString("0.####", inv)}, \"lies\": {Lies(d, give.Lies, Others(d, left))}}}";
                            })) + "]}");
                        }
                    }
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
            File.WriteAllText(file, "[\n" + string.Join(",\n", rows) + "\n]\n");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)), "motion.json"), "[\n" + string.Join(",\n", motion) + "\n]\n");
        }
    }
}
