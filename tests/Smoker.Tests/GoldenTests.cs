using System;
using System.Collections.Generic;
using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The golden cigarette's roll, through the same functions the game calls (Ignition.IsGoldenCigarette with
    /// the pack resource the game keeps): fixed for a given pack and cigarette, unchanged across that cigarette's whole
    /// smoke and an interrupted re-light, an independent 1 in 100 per cigarette.</summary>
    public class GoldenTests
    {
        private const float Margin = SmokePatch.Margin;

        /// <summary>One cigarette's drain the way MedEffect does it: the resource falls by amount (1 - Margin, set by
        /// SmokePatch) in LoopTime steps, and Residue floors it at the end, finished or interrupted.</summary>
        private static float Smoke(float hp, float fraction, List<float> seen)
        {
            var amount = Math.Min(1f, hp) > Margin * 2f ? Math.Min(1f, hp) - Margin : Math.Min(1f, hp);
            const int steps = 30;
            for (var i = 1; i <= steps * fraction; i++)
            {
                hp = Math.Max(0f, hp - amount / steps);
                seen?.Add(hp);
            }

            return (float)Math.Floor(hp);
        }

        [Theory]
        [InlineData(20f, 20)]
        [InlineData(19.5f, 20)]        // the 20th cigarette, half smoked
        [InlineData(19.001f, 20)]      // its last drain tick, before the game floors the pack
        [InlineData(19.0006f, 20)]     // float noise below that tick still counts as the same cigarette
        [InlineData(19f, 19)]          // floored: the next cigarette
        [InlineData(1f, 1)]
        [InlineData(0.4f, 1)]          // a part pack (bot loot can spawn one) still has a last cigarette
        public void KeyIsTheCigaretteBeingSmoked(float hp, int key)
        {
            Assert.Equal(key, Ignition.GoldenKey(hp));
        }

        [Fact]
        public void EmptyPackIsNeverGolden()
        {
            for (var i = 0; i < 2000; i++)
            {
                Assert.False(Ignition.IsGoldenCigarette("6745a1b2c3d4e5f6" + i.ToString("x8"), 0f));
            }
        }

        [Fact]
        public void BucketIsInRangeAndOnlyZeroIsGolden()
        {
            var rng = new Random(7);
            var seen = new bool[Ignition.GoldenOneIn];
            for (var i = 0; i < 20000; i++)
            {
                var id = MongoLikeId(rng, i);
                var key = rng.Next(1, 101);
                var b = Ignition.GoldenBucket(id, key);
                Assert.InRange(b, 0u, (uint)Ignition.GoldenOneIn - 1);
                Assert.Equal(b == 0, Ignition.GoldenRoll(id, key));
                seen[b] = true;
            }

            Assert.All(seen, Assert.True);     // every bucket reachable: 0 is 1 of 100, not of 99 or 101
        }

        [Fact]
        public void SameInputSameAnswer()
        {
            var rng = new Random(3);
            for (var i = 0; i < 500; i++)
            {
                var id = MongoLikeId(rng, i);
                Assert.Equal(Ignition.IsGoldenCigarette(id, 17f), Ignition.IsGoldenCigarette(id, 17f));
            }
        }

        [Fact]
        public void StableThroughTheSmokeAndAfterAnInterruption()
        {
            var rng = new Random(11);
            for (var p = 0; p < 300; p++)
            {
                var id = MongoLikeId(rng, p);
                var hp = 20f;
                while (hp > 0f)
                {
                    var atLight = Ignition.IsGoldenCigarette(id, hp);
                    var key = Ignition.GoldenKey(hp);
                    var seen = new List<float>();
                    // interrupted partway: the game floors the pack, which ends that cigarette
                    var fraction = rng.NextDouble() < 0.3 ? (float)rng.NextDouble() : 1f;
                    var next = Smoke(hp, fraction, seen);
                    foreach (var mid in seen)
                    {
                        Assert.Equal(key, Ignition.GoldenKey(mid));
                        Assert.Equal(atLight, Ignition.IsGoldenCigarette(id, mid));
                    }

                    // any drain at all uses the cigarette up (the floor); stopped before the first tick, the same
                    // cigarette, with the same roll, is the next one lit
                    Assert.Equal(seen.Count > 0 ? key - 1 : key, Ignition.GoldenKey(next));
                    hp = next;
                }
            }
        }

        [Fact]
        public void OneInAHundredPerCigaretteAndIndependent()
        {
            // seeded, through the production path: random ids and SPT-style ids that differ only in a counter
            foreach (var sequential in new[] { false, true })
            {
                var rng = new Random(sequential ? 2026 : 1126);
                const int packs = 20000, perPack = 20;
                int golden = 0, packsWithOne = 0, afterGolden = 0, afterGoldenGolden = 0;
                for (var p = 0; p < packs; p++)
                {
                    var id = sequential ? "6745a1b2" + "c3d4e5f607" + p.ToString("x6") : MongoLikeId(rng, p);
                    var hp = (float)perPack;
                    var previous = false;
                    var any = false;
                    while (hp > 0f)
                    {
                        var g = Ignition.IsGoldenCigarette(id, hp);
                        if (previous)
                        {
                            afterGolden++;
                            afterGoldenGolden += g ? 1 : 0;
                        }

                        golden += g ? 1 : 0;
                        any |= g;
                        previous = g;
                        hp = Smoke(hp, 1f, null);
                    }

                    packsWithOne += any ? 1 : 0;
                }

                var n = packs * perPack;
                var rate = golden / (double)n;
                var sd = Math.Sqrt(0.01 * 0.99 / n);
                Assert.InRange(rate, 0.01 - 4 * sd, 0.01 + 4 * sd);

                // a pack of 20 has at least one: 1 - 0.99^20 = 18.2%
                var withOne = packsWithOne / (double)packs;
                var sdPack = Math.Sqrt(0.182 * 0.818 / packs);
                Assert.InRange(withOne, 0.182 - 4 * sdPack, 0.182 + 4 * sdPack);

                // the cigarette after a golden one is still about 1 in 100, not tied to its neighbour
                Assert.True(afterGolden > 3000, $"{afterGolden} goldens followed by another cigarette");
                Assert.InRange(afterGoldenGolden / (double)afterGolden, 0.0, 0.03);
            }
        }

        /// <summary>A MongoDB ObjectId shape: 4-byte time, 5 random bytes, 3-byte counter (24 hex).</summary>
        private static string MongoLikeId(Random rng, int counter)
        {
            var time = 0x6745a1b2 + rng.Next(0, 86400 * 30);
            var random = new byte[5];
            rng.NextBytes(random);
            return time.ToString("x8") + BitConverter.ToString(random).Replace("-", "").ToLowerInvariant() + (counter & 0xffffff).ToString("x6");
        }
    }
}
