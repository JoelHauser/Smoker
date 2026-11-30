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

        /// <summary>The menthol pack was a default until 2026-11-30: an old config still lists it. It is retired, not deleted,
        /// so stashes holding its packs still load.</summary>
        [Fact]
        public void TheOldMentholDefaultIsRetiredNotDeleted()
        {
            var config = new SmokerConfig();
            config.Variants.Add(OldMenthol());
            var notes = SmokerContext.Upgrade(config);
            var menthol = config.Variants.Single(v => v.Id == "wilston_menthol");
            Assert.True(menthol.Retired);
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

        [Fact]
        public void MissingDefaultsAreAddedAndStaleSetsDropped()
        {
            var config = new SmokerConfig { BuffSets = new Dictionary<string, List<BuffConfig>> { ["Buffs_Smoker_W_Shakes"] = new List<BuffConfig>() } };
            SmokerContext.Upgrade(config);
            Assert.Contains(PackDescription.StandardBuzz, config.BuffSets.Keys);
            Assert.DoesNotContain("Buffs_Smoker_W_Shakes", config.BuffSets.Keys);
        }
    }
}
