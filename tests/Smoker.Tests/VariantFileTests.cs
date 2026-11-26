using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Smoker.Client;
using Smoker.Server;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The variant-file format (variants/&lt;id&gt;.json), the single cigarette item and
    /// the acquisition fields: each kind of mistake is named by its field, and the single cigarette's model fits the box
    /// it replaces.</summary>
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
            Assert.Equal("674a1b2c9f3e4d5a6b7c8d9f", v.CigaretteItem.ItemId);
            Assert.Equal(0.8, v.Gameplay.DurationScale);
            Assert.Equal(2, v.Trade.BuyLimit);
            Assert.Equal(new[] { "assault" }, v.Loot.Bots.Types);
            Assert.True(v.Creator.HasValue);
            Assert.Empty(Check(v));
        }

        [Fact]
        public void TheSingleCigaretteNeedsItsOwnUnusedId()
        {
            var v = Parse();
            v.CigaretteItem.ItemId = v.ItemId;
            Assert.Contains(Check(v), e => e.StartsWith("cigaretteItem.itemId") && e.Contains("this variant's pack"));

            v = Parse();
            v.CigaretteItem.ItemId = "573475fb24597737fb1379e1";
            Assert.Contains(Check(v), e => e.StartsWith("cigaretteItem.itemId") && e.Contains("already belongs"));

            v = Parse();
            v.CigaretteItem.Name = " ";
            Assert.Contains(Check(v), e => e == "cigaretteItem needs a name");
        }

        [Fact]
        public void TwoVariantsWithTheSameCigaretteIdCollide()
        {
            var ids = new HashSet<string>();
            var items = new HashSet<string>();
            Assert.Empty(Check(Parse(), ids, items));
            var other = Parse();
            other.Id = "red_star_2";
            other.ItemId = "674a1b2c9f3e4d5a6b7c8da0";
            Assert.Contains(Check(other, ids, items), e => e.StartsWith("cigaretteItem.itemId"));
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
            v.CigaretteItem.Loot.Rarity = -2;
            v.Dev = new VariantDev { TestOffer = true, Trader = "santa" };
            var errors = Check(v);
            foreach (var field in new[]
                     {
                         "loot.maps", "loot.containerTypes", "loot.looseLootRarity", "loot.bots.slots", "loot.bots.rarity", "trade.buyLimit",
                         "item.weight", "item.width", "cigaretteItem.loot.rarity", "dev.trader",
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

        [Fact]
        public void OnlyNewVariantsGetASingleCigarette()
        {
            var v = new VariantConfig
            {
                Id = "apollo", ItemId = "573475fb24597737fb1379e1",
                CigaretteItem = new VariantCigaretteItem { ItemId = "674a1b2c9f3e4d5a6b7c8d9f", Name = "x" },
            };
            Assert.Contains(Check(v), e => e.StartsWith("cigaretteItem needs a new variant"));
        }

        [Fact]
        public void TheSingleCigaretteModelFitsThePackBoxAndFacesOutward()
        {
            // the vanilla box: x +-30.3 mm, y 0..27.3 mm, z +-47.4 mm
            var m = CigaretteItemArt.Model(0f, 0f, 0f);
            for (var i = 0; i < m.Count; i++)
            {
                var p = m.At(i);
                Assert.True(Math.Abs(p.X) <= 0.0303f && p.Y >= -1e-6f && p.Y <= 0.0273f && Math.Abs(p.Z) <= 0.0474f, $"vertex {i} outside the box");
                Assert.True(float.IsFinite(m.Uvs[i * 2]) && m.Uvs[i * 2] >= 0f && m.Uvs[i * 2] <= 1f);
                Assert.True(m.Uvs[i * 2 + 1] >= 0f && m.Uvs[i * 2 + 1] <= 1f);
            }

            // every triangle faces away from the cigarette's axis (or along it, on the end caps)
            var tris = m.Submeshes[0];
            Assert.True(tris.Count > 0);
            var axisY = CigaretteItemArt.Radius;
            for (var t = 0; t < tris.Count; t += 3)
            {
                var a = m.At(tris[t]);
                var b = m.At(tris[t + 1]);
                var c = m.At(tris[t + 2]);
                var n = CigaretteArt.V3.Cross(b - a, c - a);
                var centre = new CigaretteArt.V3((a.X + b.X + c.X) / 3f, (a.Y + b.Y + c.Y) / 3f, (a.Z + b.Z + c.Z) / 3f);
                var outward = new CigaretteArt.V3(centre.X, centre.Y - axisY, 0f);
                if (Math.Abs(a.Z - b.Z) < 1e-7f && Math.Abs(a.Z - c.Z) < 1e-7f)
                {
                    outward = new CigaretteArt.V3(0f, 0f, centre.Z);   // an end cap: all three corners in one plane across the axis
                }

                Assert.True(CigaretteArt.V3.Dot(n, outward) > 0f, $"triangle {t / 3} faces inward");
            }

            Assert.Equal(0.0772f, CigaretteItemArt.Length, 4);
        }

        [Fact]
        public void TheCigaretteAtlasKeepsEachPartInItsRect()
        {
            var paper = Solid(256, 512, 255, 0, 0);
            var filter = Solid(256, 256, 0, 255, 0);
            var end = Solid(256, 64, 0, 0, 255);
            var tobacco = Solid(64, 64, 90, 60, 30);
            var img = CigaretteItemArt.Atlas(paper, filter, end, new[] { 1f, 1f, 0f }, tobacco, 0.08f);
            Assert.Equal(512, img.Width);
            Assert.Equal((255, 0, 0), At(img, 10, 300));
            Assert.Equal((0, 255, 0), At(img, 400, 400));
            Assert.Equal((0, 0, 255), At(img, 400, 10));
            Assert.Equal((255, 255, 0), At(img, 400, 80));
            Assert.Equal((90, 60, 30), At(img, 280, 120));
            Assert.Equal(20, img.Rgba[(300 * 512 + 10) * 4 + 3]);
        }

        private static CigaretteArt.Image Solid(int w, int h, byte r, byte g, byte b)
        {
            var img = new CigaretteArt.Image(w, h);
            for (var i = 0; i < w * h; i++)
            {
                img.Rgba[i * 4] = r;
                img.Rgba[i * 4 + 1] = g;
                img.Rgba[i * 4 + 2] = b;
                img.Rgba[i * 4 + 3] = 255;
            }

            return img;
        }

        private static (int, int, int) At(CigaretteArt.Image img, int x, int y)
        {
            var i = (y * img.Width + x) * 4;
            return (img.Rgba[i], img.Rgba[i + 1], img.Rgba[i + 2]);
        }
    }
}
