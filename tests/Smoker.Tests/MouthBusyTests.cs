using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The note when something else is used with an armed cigarette in the mouth.</summary>
    public class MouthBusyTests
    {
        [Fact]
        public void NamesTheKeyWhenBound() => Assert.Equal("Toss your cigarette first (G).", LighterRule.MouthBusyText(false, "G"));

        [Fact]
        public void PointsAtThePackWithoutAKey() =>
            Assert.Equal("Toss your cigarette first (use the pack again).", LighterRule.MouthBusyText(false, null));

        [Fact]
        public void WaitsWhileItIsThrown() => Assert.Equal("Wait until the cigarette is thrown away.", LighterRule.MouthBusyText(true, "G"));
    }
}
