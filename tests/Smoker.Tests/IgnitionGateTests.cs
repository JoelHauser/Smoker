using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    public class IgnitionGateTests
    {
        [Fact]
        public void PartsLeftOnBeforeTheFirstFrameDontLightIt()
        {
            var g = new IgnitionGate();
            Assert.False(g.Step(false, false, true, true));     // as the template is, nothing playing yet
            Assert.False(g.Step(true, false, true, true));      // the state has started, its first frame not applied
            Assert.False(g.Step(true, false, false, false));
            Assert.False(g.Step(true, false, false, true));     // an ember without a flame
        }

        [Fact]
        public void DarkThenFlameThenEmberLightsItAndItStaysLit()
        {
            var g = new IgnitionGate();
            Assert.False(g.Step(true, false, false, false));
            Assert.False(g.Step(true, false, true, false));
            Assert.True(g.Step(true, false, true, true));
            Assert.True(g.Step(false, false, false, false));
            g.Reset();
            Assert.False(g.Step(true, false, true, true));
        }

        [Fact]
        public void AFailedStrikeThenASecondStillLightsIt()
        {
            var g = new IgnitionGate();
            g.Step(true, false, false, false);
            g.Step(true, false, true, false);
            g.Step(true, false, false, false);
            g.Step(true, false, true, false);
            Assert.True(g.Step(true, false, false, true));
        }

        [Fact]
        public void PastTheLightUpItIsLit() => Assert.True(new IgnitionGate().Step(false, true, false, true));
    }
}
