using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    public class ArmedSideTests
    {
        [Fact]
        public void ItIsAllTheWayOverBeforeTheCigaretteIsAtTheLips()
        {
            Assert.Equal(0f, ArmedSide.WeightAt(0f));
            Assert.Equal(0f, ArmedSide.WeightAt(1.2f));
            Assert.Equal(1f, ArmedSide.WeightAt(2.6f));      // pack.py: M_MOUTH 3.13, T_MOUTH 4.27
            var last = 0f;
            for (var t = 0f; t < 4f; t += 0.02f)
            {
                var w = ArmedSide.WeightAt(t);
                Assert.True(w >= last && w - last < 0.03f);
                last = w;
            }
        }

        [Fact]
        public void AnArmedReachKeepsItsTimeOnTheCigarette()
        {
            // from standing off it to closed: 0.36 s before the 2026-12-03 pass; a little more since it comes in without stopping there
            ArmedGrip.ReachAt(ArmedGrip.ComesIn, out var w, out var off, out _, out _);
            Assert.True(w > 0.6f && off == 1f);
            Assert.InRange((1f - ArmedGrip.ComesIn) * ArmedGrip.ReachSeconds, 0.34f, 0.44f);
        }
    }
}
