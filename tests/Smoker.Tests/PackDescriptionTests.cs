using System.Collections.Generic;
using Smoker.Server;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The pack description: the author's text alone, plus only what the item's rows can't show (a lighter, a slower energy
    /// drain). The old "Smokable: N cigarettes per pack..." line is gone for good.</summary>
    public class PackDescriptionTests
    {
        private static VariantConfig Plain() => new VariantConfig { Id = "wilston", ItemId = "573476f124597737e04bf328" };

        [Fact]
        public void DefaultPackAddsNothing()
        {
            Assert.Equal("", PackDescription.For(new SmokerConfig(), Plain()));
            Assert.Equal("A cheap smoke.", PackDescription.Under("A cheap smoke.", ""));
            Assert.Null(PackDescription.Under(null, ""));
        }

        [Fact]
        public void NoCountBoilerplateWhateverTheOverrides()
        {
            var v = Plain();
            v.Gameplay = new VariantGameplay { Cigarettes = 10, DurationScale = 0.8, RequireLighter = true, PainReliefSeconds = 0 };
            var text = PackDescription.For(new SmokerConfig(), v);
            Assert.Equal("Needs a lighter in your gear.", text);
            Assert.DoesNotContain("Smokable", text);
            Assert.DoesNotContain("per pack", text);
        }

        [Fact]
        public void SlowerEnergyDrainIsDescribed()
        {
            var v = Plain();
            v.Gameplay = new VariantGameplay { Effects = new List<VariantEffect> { new() { Type = "energyDrain", Value = 25, Duration = 300 } } };
            Assert.Equal("Energy drains 25% slower for 5 min after a finished cigarette.", PackDescription.For(new SmokerConfig(), v));
        }

        [Theory]
        [InlineData("A cheap smoke. ", "Needs a lighter.", "A cheap smoke.\n\nNeeds a lighter.")]
        [InlineData("", "Needs a lighter.", "Needs a lighter.")]
        [InlineData(null, "Needs a lighter.", "Needs a lighter.")]
        public void GoesUnderTheFlavourText(string flavour, string text, string expected) =>
            Assert.Equal(expected, PackDescription.Under(flavour, text));
    }
}
