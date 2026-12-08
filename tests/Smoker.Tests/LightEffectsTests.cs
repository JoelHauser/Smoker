using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>Weapon down, the light-up gives what the use hadn't given yet: the total less what the game gave so far, never past the
    /// total and never the other way round.</summary>
    public class LightEffectsTests
    {
        [Theory]
        [InlineData(3f, 0f, 3f)]          // nothing given yet: all of it
        [InlineData(3f, 0.4f, 2.6f)]      // some given during the light-up
        [InlineData(3f, 3f, 0f)]          // all given
        [InlineData(3f, 3.2f, 0f)]        // (past it: nothing, never a take-back)
        [InlineData(-0.5f, 0f, -0.5f)]    // water taken: all of it
        [InlineData(-0.5f, -0.1f, -0.4f)]
        [InlineData(-0.5f, -0.6f, 0f)]
        [InlineData(0f, 0f, 0f)]
        public void RestIsWhatIsStillDue(float total, float gained, float rest) =>
            Assert.Equal(rest, LightEffects.Rest(total, gained), 4);
    }
}
