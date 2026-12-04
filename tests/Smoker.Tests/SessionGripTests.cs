using System.Collections.Generic;
using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    public class SessionGripTests
    {
        [Fact]
        public void ArmedSmokingIsNeverInTheV()
        {
            var g = new SessionGrip(new System.Random(3));
            var seen = new HashSet<int>();
            for (var i = 0; i < 200; i++)
            {
                var pick = g.For($"a:{i}", -1, false, notV: true);
                Assert.InRange(pick, 1, 2);
                seen.Add(pick);
            }

            Assert.Equal(2, seen.Count);
            Assert.Equal(SessionGrip.NotVFallback, g.For("x", 0, false, notV: true));         // a forced V: the pinch
            var v = new SessionGrip(new System.Random(4));
            string held = null;
            for (var i = 0; held == null && i < 50; i++)
            {
                if (v.For($"c:{i}", -1, false) == 0)
                {
                    held = $"c:{i}";                                                          // a cigarette first held in the V ...
                }
            }

            Assert.NotNull(held);
            Assert.InRange(v.For(held, -1, false, notV: true), 1, 2);                          // ... lit again armed: not the V
        }

        [Fact]
        public void ACigaretteKeepsItsGrip()
        {
            var g = new SessionGrip(new System.Random(1));
            var first = g.For("pack:20", -1, false);
            for (var i = 19; i > 10; i--)
            {
                g.For($"pack:{i}", -1, false);
                Assert.Equal(first, g.For("pack:20", -1, false));
            }
        }

        [Fact]
        public void EveryGripComesUpAndNeverTwiceRunning()
        {
            var g = new SessionGrip(new System.Random(2));
            var seen = new HashSet<int>();
            var last = -1;
            for (var i = 0; i < 200; i++)
            {
                var pick = g.For($"p:{i}", -1, false);
                Assert.InRange(pick, 0, 2);
                Assert.NotEqual(last, pick);
                seen.Add(last = pick);
            }

            Assert.Equal(3, seen.Count);
        }

        [Fact]
        public void ForcedWinsAndLeavesTheCigarettesOwnAlone()
        {
            var g = new SessionGrip(new System.Random(3));
            var own = g.For("p:1", -1, false);
            Assert.Equal((own + 1) % 3, g.For("p:1", (own + 1) % 3, false));
            Assert.Equal(own, g.For("p:1", -1, false));
        }

        [Fact]
        public void MatchesAreAlwaysTheV() => Assert.Equal(0, new SessionGrip(new System.Random(4)).For("p:1", 2, true));

        [Fact]
        public void ClipNames()
        {
            Assert.Equal("smoker_start_zibbo", SessionGrip.Clip("smoker_start_zibbo", 0));
            Assert.Equal("smoker_start_zibbo_pinch", SessionGrip.Clip("smoker_start_zibbo", 1));
            Assert.Equal("smoker_flick_b_cupped", SessionGrip.Clip("smoker_flick_b", 2));
        }
    }
}
