using System.Collections.Generic;
using Smoker.Server;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The pack description is written from the same numbers the item and the buzz are built from.</summary>
    public class PackDescriptionTests
    {
        private static VariantConfig Plain() => new VariantConfig { Id = "wilston", ItemId = "573476f124597737e04bf328" };

        [Fact]
        public void DefaultPackReadsAsBuilt()
        {
            var text = PackDescription.For(new SmokerConfig(), Plain());
            Assert.Equal(
                "Smokable: 20 cigarettes per pack, one per use. The stats listed are for one cigarette.\n" +
                "Per cigarette: +3 energy, -0.5 hydration, 180 s of pain relief.\n" +
                "Buzzed for 4 min: heals 60 HP over 1 min, +15 Stress Resistance, +10 Attention, +10 Perception, +10 Endurance.\n" +
                "Then a 1 min comedown: -10 Stress Resistance, -4.8 energy.\n" +
                "The buzz doesn't stack: another cigarette within 5 min adds nothing to it.", text);
        }

        [Fact]
        public void VariantOverridesShow()
        {
            var v = Plain();
            v.Gameplay = new VariantGameplay { Cigarettes = 10, DurationScale = 0.8, RequireLighter = true, PainReliefSeconds = 0 };
            var lines = PackDescription.For(new SmokerConfig(), v).Split('\n');
            Assert.Equal("Smokable: 10 cigarettes per pack, one per use. The stats listed are for one cigarette. It burns 20% faster than most.", lines[0]);
            Assert.Equal("Needs a lighter in your gear.", lines[1]);
            Assert.Equal("Per cigarette: +3 energy, -0.5 hydration.", lines[2]);
        }

        [Fact]
        public void OwnBuzzIsNamedForTheVariant()
        {
            var v = Plain();
            v.Gameplay = new VariantGameplay { Buffs = new List<BuffConfig> { new BuffConfig { BuffType = "MaxStamina", Value = 10, Duration = 90 } } };
            Assert.Equal("Buffs_Smoker_V_wilston", PackDescription.BuzzOf(new SmokerConfig(), v));
            Assert.Contains("Buzzed for 90 s: +10 max stamina.", PackDescription.For(new SmokerConfig(), v));
            Assert.Equal(PackDescription.StandardBuzz, PackDescription.BuzzOf(new SmokerConfig(), Plain()));
        }

        [Theory]
        [InlineData("A cheap smoke. ", "Smokable.", "A cheap smoke.\n\nSmokable.")]
        [InlineData("", "Smokable.", "Smokable.")]
        [InlineData(null, "Smokable.", "Smokable.")]
        public void GoesUnderTheFlavourText(string flavour, string text, string expected) =>
            Assert.Equal(expected, PackDescription.Under(flavour, text));

        [Theory]
        [InlineData(60, "1 min")]
        [InlineData(240, "4 min")]
        [InlineData(90, "90 s")]
        [InlineData(7.5, "7.5 s")]
        public void TimesRead(double seconds, string text) => Assert.Equal(text, PackDescription.Time(seconds));
    }
}
