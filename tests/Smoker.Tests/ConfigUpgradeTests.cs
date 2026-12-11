using System.Collections.Generic;
using System.Linq;
using Smoker.Server;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>An older config.json brought up to date (SmokerContext.Upgrade).</summary>
    public class ConfigUpgradeTests
    {
        private static VariantConfig OldMenthol() => new VariantConfig
        {
            Id = "wilston_menthol", ItemId = "6b08abfe0e966668cdd164a1", CloneFrom = "573476f124597737e04bf328", Name = "Wilston Menthol cigarettes",
        };

        /// <summary>The menthol pack was a default until 2026-11-30: an old config still lists it, retired or not. It is
        /// deleted (Joel 2026-12-07), and only it.</summary>
        [Fact]
        public void TheOldMentholDefaultIsDeleted()
        {
            var config = new SmokerConfig();
            var before = config.Variants.Count;
            var mine = new VariantConfig { Id = "my_brand", ItemId = "6c1a8e2f4b7d9035e1f2a3b6", CloneFrom = "573476f124597737e04bf328", Name = "Mine" };
            var retired = OldMenthol();
            retired.Retired = true;
            config.Variants.Add(OldMenthol());
            config.Variants.Add(mine);
            config.Variants.Add(retired);
            var notes = SmokerContext.Upgrade(config);
            Assert.DoesNotContain(config.Variants, v => v.Id == "wilston_menthol");
            Assert.Contains(mine, config.Variants);
            Assert.Equal(before + 1, config.Variants.Count);
            Assert.Single(notes);
            Assert.Empty(SmokerContext.Upgrade(config));            // once only
        }

        [Fact]
        public void OtherBrandsAreLeftAlone()
        {
            var config = new SmokerConfig();
            var own = new VariantConfig { Id = "my_menthol", ItemId = "6c1a8e2f4b7d9035e1f2a3b6", CloneFrom = "573476f124597737e04bf328", Name = "Mine" };
            config.Variants.Add(own);
            Assert.Empty(SmokerContext.Upgrade(config));
            Assert.False(own.Retired);
            Assert.All(config.Variants, v => Assert.False(v.Retired));
        }

    }
}
