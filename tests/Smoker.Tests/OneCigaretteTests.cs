using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>One use takes one cigarette's share of the pack, a hair less, so the float total never rounds a whole
    /// cigarette away; the last part of one is taken as it is.</summary>
    public class OneCigaretteTests
    {
        [Theory]
        [InlineData(20f, 20f, (1f - SmokePatch.Margin) / 20f)]
        [InlineData(1f, 20f, (1f - SmokePatch.Margin) / 20f)]
        [InlineData(0.5f, 20f, (0.5f - SmokePatch.Margin) / 20f)]
        [InlineData(0.0015f, 20f, 0.0015f / 20f)]
        public void TakesOneCigarette(float left, float perPack, float expected) =>
            Assert.Equal(expected, SmokePatch.OneCigarette(left, perPack), 7);

        [Fact]
        public void APackLastsItsCount()
        {
            var left = 20f;
            var smoked = 0;
            while (left > 0f && smoked < 25)
            {
                left -= SmokePatch.OneCigarette(left, 20f) * 20f;
                smoked++;
                if (left < SmokePatch.Margin * 2f)
                {
                    left = 0f;      // the game treats a sliver as empty
                }
            }

            Assert.InRange(smoked, 20, 21);
        }
    }
}
