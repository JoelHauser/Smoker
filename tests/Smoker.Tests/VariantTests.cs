using System.Collections.Generic;
using System.Linq;
using Smoker.Server;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>Variant validation (server): every default is valid, and each kind of mistake is caught with a message
    /// that names the field, without stopping the others.</summary>
    public class VariantTests
    {
        private static readonly HashSet<string> Db = new HashSet<string>
        {
            "573475fb24597737fb1379e1", "573476d324597737da2adc13", "573476f124597737e04bf328", "5734770f24597738025ee254",
        };

        private static List<string> Check(VariantConfig v, SmokerConfig config = null, HashSet<string> ids = null, HashSet<string> items = null) =>
            Variants.Validate(v, config ?? new SmokerConfig(), id => Db.Contains(id), ids ?? new HashSet<string>(), items ?? new HashSet<string>());

        /// <summary>The worked example of docs/variants.md: a new brand from existing assets only (the Strike pack, tinted).</summary>
        private static VariantConfig Example() => new VariantConfig
        {
            Id = "strike_blue",
            ItemId = "6c1a8e2f4b7d9035e1f2a3b4",
            CloneFrom = "5734770f24597738025ee254",
            Name = "Strike Blue cigarettes",
            ShortName = "Blue",
            Description = "Strike in a blue pack. Same smoke, harder to come by.",
            Look = new VariantLook { Cigarette = "Strike", PackTint = "#6FA8DC" },
            Loot = new VariantLoot { Rarity = 0.25 },
        };

        [Fact]
        public void DefaultsAreTheFourVanillaPacks() =>
            Assert.Equal(new[] { "apollo", "malboro", "wilston", "strike" }, Variants.Defaults().Select(v => v.Id).ToArray());

        [Fact]
        public void ExampleIsValid() => Assert.Empty(Check(Example()));

        [Fact]
        public void DefaultsAreValid()
        {
            var config = new SmokerConfig();
            var ids = new HashSet<string>();
            var items = new HashSet<string>();
            foreach (var v in config.Variants)
            {
                Assert.Empty(Check(v, config, ids, items));
            }
        }

        [Fact]
        public void ExampleSharesTheStrikeModelWithItsOwnArt()
        {
            var v = Example();
            Assert.Equal("5734770f24597738025ee254", v.CloneFrom);
            Assert.DoesNotContain(v.ItemId, Db);
            Assert.False(string.IsNullOrEmpty(v.Look.PackTint));
            Assert.Equal("Strike", Variants.LookOf(v));
        }

        [Fact]
        public void RarityIsNotStrength()
        {
            var v = Example();
            Assert.True(v.Loot.Rarity < 1);
        }

        [Theory]
        [InlineData("itemId", "573476f124597737e04bf328")]   // a new variant may not take an existing item's id
        [InlineData("itemId", "not-an-id")]
        [InlineData("cloneFrom", "ffffffffffffffffffffffff")]
        public void BadIdsAreNamed(string field, string value)
        {
            var v = Example();
            if (field == "itemId") v.ItemId = value; else v.CloneFrom = value;
            Assert.Contains(Check(v), e => e.Contains(field));
        }

        [Fact]
        public void DuplicatesAreCaught()
        {
            var ids = new HashSet<string>();
            var items = new HashSet<string>();
            Assert.Empty(Check(Example(), null, ids, items));
            var again = Check(Example(), null, ids, items);
            Assert.Contains(again, e => e.Contains("used by another variant") && e.StartsWith("id"));
            Assert.Contains(again, e => e.Contains("used by another variant") && e.StartsWith("itemId"));
        }

        [Fact]
        public void OptionalFieldsAreChecked()
        {
            var v = Example();
            v.Look.PackTint = "green";
            v.Look.PackTexture = "../secret.png";
            v.Look.Cigarette = "Camel";
            v.Gameplay.Cigarettes = 0;
            v.Gameplay.EffectProfile = "nope";
            v.Loot.Rarity = -1;
            v.Trade = new VariantTrade { Trader = "nobody", Price = 0, Currency = "BTC" };
            var errors = Check(v);
            foreach (var field in new[] { "packTint", "packTexture", "look.cigarette", "cigarettes", "effectProfile", "rarity", "trade.trader", "trade.price", "trade.currency" })
            {
                Assert.Contains(errors, e => e.Contains(field));
            }
        }

        [Fact]
        public void VanillaPackMustExistAndNeedsNoName()
        {
            Assert.Empty(Check(new VariantConfig { Id = "apollo", ItemId = "573475fb24597737fb1379e1" }));
            Assert.Contains(Check(new VariantConfig { Id = "ghost", ItemId = "6c1a8e2f4b7d9035e1f2a3b5" }), e => e.Contains("needs cloneFrom"));
        }

        [Fact]
        public void StableIdsAreStableAndValid()
        {
            var a = Variants.StableId("offer|x|y");
            Assert.Equal(a, Variants.StableId("offer|x|y"));
            Assert.NotEqual(a, Variants.StableId("offer|x|z"));
            Assert.True(SPTarkov.Server.Core.Models.Common.MongoId.IsValidMongoId(a));
        }

        [Fact]
        public void CustomArtFieldsAreOptionalAndValidated()
        {
            var good = Example();
            good.Look.PackTexture = "blue_faces.png";
            good.Look.PackLayout = "faces";
            good.Look.PackNormal = "blue_faces_n.png";
            good.Look.PackGloss = 0.25;
            good.Look.PaperTexture = "blue_paper.png";
            good.Look.FilterTexture = "blue_tipping.png";
            good.Look.FilterEndTexture = "blue_filter_end.png";
            good.Look.BandColor = "#2E7D5B";
            Assert.Empty(Check(good));

            var bad = Example();
            bad.Look.PackLayout = "cube";
            bad.Look.PackNormal = "../normal.png";
            bad.Look.PackGloss = 1.5;
            bad.Look.PaperTexture = "C:/paper.png";
            bad.Look.FilterTexture = "tipping.tga";
            bad.Look.FilterEndTexture = "sub/end.png";
            bad.Look.BandColor = "green";
            var errors = Check(bad);
            foreach (var field in new[] { "packLayout", "packNormal", "packGloss", "paperTexture", "filterTexture", "filterEndTexture", "bandColor" })
            {
                Assert.Contains(errors, e => e.Contains(field));
            }
        }

        [Fact]
        public void TheFacesLayoutNeedsArtworkDrawnForIt()
        {
            var v = Example();
            v.Look.PackLayout = "faces";
            v.Look.PackTexture = null;
            Assert.Contains(Check(v), e => e.Contains("packLayout 'faces' needs"));
        }
    }
}
