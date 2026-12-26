using System;
using Smoker.Client;
using UnityEngine;
using Xunit;

namespace Smoker.Tests
{
    public class ArmedPuffsTests
    {
        private const float Dt = 1f / 60f;

        private static (int Draws, int Breaths) Run(ArmedPuffs p, float from, float to, Func<float, bool> free, Action<float> each = null)
        {
            int draws = 0, breaths = 0;
            var was = p.Drawing;
            for (var t = from; t < to; t += Dt)
            {
                each?.Invoke(t);
                var breath = p.Update(t, free(t), out _);
                if (p.Drawing && !was)
                {
                    draws++;
                }

                Assert.False(breath > 0f && p.Drawing);      // never out while drawing in
                breaths += breath > 0f ? 1 : 0;
                was = p.Drawing;
            }

            return (draws, breaths);
        }

        [Fact]
        public void ThePmcPuffsWithNoHandAtAll()
        {
            var rng = new System.Random(1);
            var p = new ArmedPuffs(0f, () => (float)rng.NextDouble());
            var (draws, breaths) = Run(p, 0f, 60f, _ => true);
            Assert.InRange(draws, 2, 4);                     // a draw every 16-26 s after the exhale (was 5-9 a minute)
            Assert.InRange(draws - breaths, 0, 1);           // one breath per draw
        }

        [Fact]
        public void ABusyHandHoldsTheNextDrawBackOnly()
        {
            var rng = new System.Random(2);
            var p = new ArmedPuffs(0f, () => (float)rng.NextDouble());
            Assert.Equal((0, 0), Run(p, 0f, 20f, _ => false));
            var (draws, _) = Run(p, 20f, 25f, _ => true);
            Assert.Equal(1, draws);
        }

        [Fact]
        public void OneDrawAtATime()
        {
            var p = new ArmedPuffs(0f, () => 0.5f);
            Assert.True(p.Draw(1f, 1.2f, 0.6f, 0.75f));
            Assert.False(p.Draw(1.5f, 1.2f, 0.6f, 0.75f));   // still drawing
            p.Update(2.3f, true, out _);
            Assert.False(p.Drawing);
            Assert.False(p.Draw(2.4f, 1.2f, 0.6f, 0.75f));   // the breath still in
            Assert.True(p.Busy);
            var breaths = 0;
            for (var t = 2.4f; t < 4f; t += Dt)
            {
                breaths += p.Update(t, true, out _) > 0f ? 1 : 0;
            }

            Assert.Equal(1, breaths);
        }

        [Fact]
        public void ADrawCutShortIsStillLetOutOnce()
        {
            var p = new ArmedPuffs(0f, () => 0.5f);
            p.Draw(1f, 1.5f, 0.6f, 0.75f);
            p.Cut(1.3f);
            p.Cut(1.4f);
            Assert.False(p.Drawing);
            Assert.Equal((0, 1), Run(p, 1.4f, 4f, _ => false));
        }

        [Fact]
        public void TheHandStandsOffTheCigaretteOnTheWayAndOpensOnItFirst()
        {
            foreach (var u in new[] { 0f, 0.2f, 0.4f, ArmedGrip.ComesIn })
            {
                ArmedGrip.ReachAt(u, out _, out var off, out var hold, out _);
                Assert.Equal(1f, off, 3);
                Assert.Equal(0f, hold, 3);
            }

            ArmedGrip.ReachAt(1f, out var w, out var at, out var closed, out _);
            Assert.Equal((1f, 0f, 1f), (w, at, closed));
            for (var u = 0f; u <= 1f; u += 0.02f)
            {
                // it closes only on the cigarette (it opens as it backs off), and is well off it before it is far on its way home
                ArmedGrip.ReachAt(u, out _, out var ro, out var rh, out _);
                Assert.False(rh > 0.1f && ro > 0.06f);
                ArmedGrip.HomeAt(u, out var hw, out var ho, out var hh, out _);
                Assert.False(hh > 0.4f && ho > 0.25f);
                Assert.False(ho < 0.45f && hw < 0.97f);
            }
        }

        [Fact]
        public void TheHandNeverStopsOnItsWayToTheLipsOrBack()
        {
            // the way (about 0.45 m) and the standing off (0.06 m) together, as the hand's least speed between setting off and arriving
            float Slowest(System.Func<float, (float, float)> at, float seconds, float from, float to)
            {
                var least = 99f;
                for (var u = from; u < to; u += 0.02f)
                {
                    var (w0, o0) = at(u);
                    var (w1, o1) = at(u + 0.02f);
                    least = System.Math.Min(least, (System.Math.Abs(w1 - w0) * 0.45f + System.Math.Abs(o1 - o0) * 0.06f) / (0.02f * seconds));
                }

                return least;
            }

            Assert.True(Slowest(u => { ArmedGrip.ReachAt(u, out var w, out var o, out _, out _); return (w, o); }, ArmedGrip.ReachSeconds, 0.1f, 0.74f) > 0.12f);
            Assert.True(Slowest(u => { ArmedGrip.HomeAt(u, out var w, out var o, out _, out _); return (w, o); }, ArmedGrip.HomeSeconds, 0.1f, 0.9f) > 0.12f);
            foreach (var u in new[] { 0f, 1f })
            {
                ArmedGrip.HomeAt(u, out var w, out var o, out var h, out var f);
                Assert.Equal((1f - u, u, 1f - u, 1f - u), (w, o, h, f));
            }
        }

        [Fact]
        public void EveryOpenedFingerRotationIsARotation()
        {
            for (var g = 0; g < 3; g++)
            {
                Assert.InRange(ArmedGrip.Approach[g].magnitude, 0.055f, 0.09f);
                foreach (var q in new[] { ArmedGrip.LookTurn[g], ArmedGrip.Off[g, 1, 0], ArmedGrip.Off[g, 4, 2] })
                {
                    Assert.InRange(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w, 0.999f, 1.001f);
                }
            }
        }
    }
}
