using System;
using System.Collections.Generic;
using System.Linq;
using EFT;
using EFT.InventoryLogic;

namespace Smoker.Client
{
    /// <summary>Which brand a pack is and which ignition tool lights it. Both are derived, never random, so every client
    /// that sees the same player and pack agrees (Fika: the pack is the observed meds controller's item, the tool comes
    /// from the observed player's synced inventory). The debug overrides apply to your own player only.</summary>
    internal static class Ignition
    {
        public static readonly Dictionary<string, Brand> Brands = new Dictionary<string, Brand>
        {
            ["573475fb24597737fb1379e1"] = Brand.Apollo,     // Apollo Soyuz cigarettes
            ["573476d324597737da2adc13"] = Brand.Malboro,    // Malboro Cigarettes
            ["573476f124597737e04bf328"] = Brand.Wilston,    // Wilston cigarettes
            ["5734770f24597738025ee254"] = Brand.Strike,     // Strike Cigarettes
        };

        public static readonly Dictionary<string, Tool> Tools = new Dictionary<string, Tool>
        {
            ["56742c284bdc2d98058b456d"] = Tool.Disposable,      // Crickent lighter
            ["56742c2e4bdc2d95058b456d"] = Tool.Zibbo,           // Zibbo lighter
            ["5939a00786f7742fe8132936"] = Tool.GoldZibbo,       // Golden Zibbo lighter
            ["5e2af37686f774755a234b65"] = Tool.SurvL,           // SurvL Survivor Lighter
            ["57347b8b24597737dd42e192"] = Tool.Matches,         // Classic matches
            ["5e2af2bc86f7746d3f3c33fc"] = Tool.HuntingMatches,  // Hunting matches
        };

        /// <summary>Whether this cigarette is the rare golden one: 1 in 100, rolled once per new cigarette and never at
        /// random. The roll is a hash of the pack's item id and the cigarettes left in it, so every client that sees the
        /// same pack (Fika: the observed meds controller's item) agrees, and each cigarette from a pack is its own
        /// independent roll. The debug override applies to your own player only.</summary>
        public static bool IsGolden(Item pack, bool yours)
        {
            if (yours && SmokerPlugin.ForceGolden.Value != GoldenChoice.Auto)
            {
                return SmokerPlugin.ForceGolden.Value == GoldenChoice.Golden;
            }

            if (!(pack is FoodDrink food) || food.FoodDrinkComponent == null)
            {
                return false;
            }

            // the cigarettes left, counting the one being smoked: the game drains the pack's resource over the smoke
            // (k -> k-1), rounded up it stays k from the setup to the last drag, so the answer never changes mid-smoke
            var left = UnityEngine.Mathf.CeilToInt(food.FoodDrinkComponent.HpPercent - 0.001f);
            return GoldenRoll(pack.Id.ToString(), left);
        }

        /// <summary>The roll itself (pure, for tests): FNV-1a over the id and the count, 1 in 100.</summary>
        public static bool GoldenRoll(string packId, int left)
        {
            unchecked
            {
                var h = 2166136261u;
                foreach (var c in packId + ":" + left)
                {
                    h = (h ^ c) * 16777619u;
                }

                h ^= h >> 15;
                h *= 0x2c1b3c6du;
                h ^= h >> 12;
                return h % 100u == 0u;
            }
        }

        public static Brand BrandOf(Item pack, bool yours)
        {
            if (yours && SmokerPlugin.ForceBrand.Value != BrandChoice.Auto)
            {
                return (Brand)((int)SmokerPlugin.ForceBrand.Value - 1);
            }

            if (pack == null)
            {
                return Brand.Generic;
            }

            // a variant names its cigarette look (server config look.cigarette); the vanilla table is the fallback
            var variant = Backend.VariantOf(pack.TemplateId.ToString());
            if (variant != null && Enum.TryParse(variant.Cigarette, true, out Brand look))
            {
                return look;
            }

            return Brands.TryGetValue(pack.TemplateId.ToString(), out var b) ? b : Brand.Generic;
        }

        /// <summary>The ignition tool: the first id of the mod's lighter list (Packs.LighterIds, in its order: that order is
        /// the preference) that the player carries anywhere in their equipment, as its tool kind. An id in the list
        /// with no animation of its own shows the disposable lighter; nothing carried (when lighters aren't required)
        /// shows the disposable lighter, as before. Nothing is consumed: lighters and matches never were.</summary>
        public static (Tool Tool, string Why) Choose(Player player, bool yours)
        {
            if (yours && SmokerPlugin.ForceTool.Value != ToolChoice.Auto)
            {
                return ((Tool)((int)SmokerPlugin.ForceTool.Value - 1), "forced in the debug settings");
            }

            try
            {
                var carried = new HashSet<string>(player.Inventory.GetPlayerItems(EPlayerItems.Equipment).Select(i => i.TemplateId.ToString()));
                foreach (var id in Backend.Config.Packs.LighterIds)
                {
                    if (carried.Contains(id))
                    {
                        return Tools.TryGetValue(id, out var t) ? (t, $"carries {id}") : (Tool.Disposable, $"carries {id} (no animation of its own)");
                    }
                }
            }
            catch (System.Exception ex)
            {
                return (Tool.Disposable, $"inventory unreadable ({ex.Message})");
            }

            return (Tool.Disposable, "no lighter or matches carried");
        }

        /// <summary>Real seconds the golden light-up's reveal and twirl add (tools/clips/golden.py LENGTH, 7.50 clip s, at
        /// the slowest pace the F12 setting allows, plus a margin): the game's use time is lengthened by this much so the
        /// smoking after the light-up is as long as a normal cigarette's.</summary>
        public const float GoldenExtraSeconds = 7.50f / 0.85f + 0.3f;

        public static string LightClip(Tool tool) => tool switch
        {
            Tool.Zibbo => "smoker_start_zibbo",
            Tool.GoldZibbo => "smoker_start_zibbo",
            Tool.SurvL => "smoker_start_surv",
            Tool.Matches => "smoker_start_match",
            Tool.HuntingMatches => "smoker_start_hunt",
            _ => null,                 // the disposable lighter: its own three variants (LightVariant)
        };

        public static bool IsMatch(Tool tool) => tool == Tool.Matches || tool == Tool.HuntingMatches;
    }
}
