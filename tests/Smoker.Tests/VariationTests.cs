using Smoker.Client;
using Smoker.Server;
using Xunit;

namespace Smoker.Tests
{
    public class VariationTests
    {
        [Fact]
        public void NeverTheSameTwiceAndEveryOneComesUp()
        {
            var r = new System.Random(1);
            var seen = new int[3];
            var last = -1;
            for (var i = 0; i < 3000; i++)
            {
                var k = ClipLibrary.PickKind(3, -1, last, r.Next);
                Assert.InRange(k, 0, 2);
                Assert.NotEqual(last, k);
                seen[last = k]++;
            }

            Assert.All(seen, n => Assert.InRange(n, 800, 1200));
            Assert.Equal(2, ClipLibrary.PickKind(3, 2, 2, r.Next));
        }

        [Fact]
        public void AnyColourBehindAnItemAndOldFoodSoundGone()
        {
            Assert.True(ItemBackground.TryParse("#1aB0ff", out var r, out var g, out var b));
            Assert.Equal((26, 176, 255), (r, g, b));
            foreach (var bad in new[] { null, "", "violet", "#12345", "#12345g", "1234567" })
            {
                Assert.False(ItemBackground.TryParse(bad, out _, out _, out _));
                Assert.False(Variants.IsHexColor(bad));
            }

            var config = new Smoker.Server.SmokerConfig();
            Assert.Equal("", config.Packs.ItemSound);
            config.Packs.ItemSound = "food_snack";
            Assert.Single(SmokerContext.Upgrade(config));
            Assert.Equal("", config.Packs.ItemSound);
            config.Packs.ItemSound = "jewelry";
            SmokerContext.Upgrade(config);
            Assert.Equal("jewelry", config.Packs.ItemSound);
        }
    }
}
