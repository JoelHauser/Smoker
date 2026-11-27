using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Smoker.Client;
using Smoker.Server;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The variant-file format (variants/&lt;id&gt;.json) and the acquisition fields: each kind of mistake is named
    /// by its field; a file from 0.2.0 with a single cigarette (removed in 0.2.1) still loads as a pack.</summary>
    public class VariantFileTests
    {
        private static readonly HashSet<string> Db = new HashSet<string>
        {
            "573475fb24597737fb1379e1", "573476d324597737da2adc13", "573476f124597737e04bf328", "5734770f24597738025ee254",
        };

        private static List<string> Check(VariantConfig v, HashSet<string> ids = null, HashSet<string> items = null) =>
            Variants.Validate(v, new Smoker.Server.SmokerConfig(), id => Db.Contains(id), ids ?? new HashSet<string>(), items ?? new HashSet<string>());

        // a variant file as an authoring tool writes it, camelCase, with its own metadata block (ignored by the server)
        private const string File = @"{
  ""id"": ""red_star"",
  ""itemId"": ""674a1b2c9f3e4d5a6b7c8d9e"",
  ""cloneFrom"": ""573476d324597737da2adc13"",
  ""name"": ""Red Star cigarettes"",
  ""shortName"": ""Red Star"",
  ""description"": ""Unfiltered-tasting, filtered anyway."",
  ""look"": { ""cigarette"": ""Malboro"", ""packLayout"": ""faces"", ""packTexture"": ""red_star.pack.png"", ""packGloss"": 0.2,
              ""paperTexture"": ""red_star.paper.png"", ""bandColor"": ""#C0A040"" },
  ""gameplay"": { ""cigarettes"": 10, ""nicotine"": 1.3, ""durationScale"": 0.8, ""requireLighter"": true,
                  ""buffs"": [ { ""buffType"": ""SkillRate"", ""skillName"": ""StressResistance"", ""value"": 12, ""duration"": 180, ""delay"": 1 } ] },
  ""loot"": { ""rarity"": 0.2, ""looseLootRarity"": 0.1, ""maps"": [""bigmap"", ""factory4_day""],
              ""containerTypes"": [""578f87b7245977356274f2cd""],
              ""bots"": { ""enabled"": true, ""rarity"": 0.1, ""types"": [""assault""], ""slots"": [""Pockets""] } },
  ""trade"": { ""trader"": ""prapor"", ""price"": 4200, ""currency"": ""RUB"", ""loyaltyLevel"": 2, ""stock"": 3, ""buyLimit"": 2 },
  ""item"": { ""weight"": 0.025, ""fleaPrice"": 5000, ""canSellOnFlea"": false },
  ""cigaretteItem"": { ""itemId"": ""674a1b2c9f3e4d5a6b7c8d9f"", ""name"": ""Red Star cigarette"", ""shortName"": ""Red Star"",
                       ""loot"": { ""rarity"": 0.5, ""containers"": true, ""looseLoot"": true } },
  ""dev"": { ""testOffer"": false },
  ""creator"": { ""schema"": 1, ""projectId"": ""x"", ""build"": 3 }
}";

        private static VariantConfig Parse() => JsonSerializer.Deserialize<VariantConfig>(File, SmokerJson.Read);

        [Fact]
        public void AVariantFileParsesAndIsValid()
        {
            var v = Parse();
            Assert.True(v.CigaretteItem.HasValue);          // a 0.2.0 file's single cigarette: read, ignored
            Assert.Equal(0.8, v.Gameplay.DurationScale);
            Assert.Equal(2, v.Trade.BuyLimit);
            Assert.Equal(new[] { "assault" }, v.Loot.Bots.Types);
            Assert.True(v.Creator.HasValue);
            Assert.Empty(Check(v));
        }

        [Fact]
        public void AcquisitionMistakesAreNamed()
        {
            var v = Parse();
            v.Loot.Maps = new List<string> { "Big Map!" };
            v.Loot.ContainerTypes = new List<string> { "drawer" };
            v.Loot.LooseLootRarity = 20;
            v.Loot.Bots.Slots = new List<string> { "Hat" };
            v.Loot.Bots.Rarity = 0;
            v.Trade.BuyLimit = -1;
            v.Item.Weight = 9;
            v.Item.Width = 5;
            v.Dev = new VariantDev { TestOffer = true, Trader = "santa" };
            var errors = Check(v);
            foreach (var field in new[]
                     {
                         "loot.maps", "loot.containerTypes", "loot.looseLootRarity", "loot.bots.slots", "loot.bots.rarity", "trade.buyLimit",
                         "item.weight", "item.width", "dev.trader",
                     })
            {
                Assert.Contains(errors, e => e.StartsWith(field));
            }
        }

        [Fact]
        public void BuffAndGameplayMistakesAreNamed()
        {
            var v = Parse();
            v.Gameplay.DurationScale = 10;
            v.Gameplay.Buffs = new List<Smoker.Server.BuffConfig>
            {
                new Smoker.Server.BuffConfig { BuffType = "Flight", Duration = 10 },
                new Smoker.Server.BuffConfig { BuffType = "SkillRate", SkillName = "Juggling", Duration = 0 },
            };
            var errors = Check(v);
            Assert.Contains(errors, e => e.StartsWith("gameplay.durationScale"));
            Assert.Contains(errors, e => e.StartsWith("gameplay.buffs[0].buffType"));
            Assert.Contains(errors, e => e.StartsWith("gameplay.buffs[1].skillName"));
            Assert.Contains(errors, e => e.StartsWith("gameplay.buffs[1].duration"));
        }
    }
}
