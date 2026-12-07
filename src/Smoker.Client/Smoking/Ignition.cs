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

        /// <summary>The golden cigarette's odds: 1 in this many, an independent roll for each cigarette.</summary>
        public const int GoldenOneIn = 100;

        /// <summary>Whether this cigarette is the rare golden one: 1 in GoldenOneIn for each cigarette, decided by the pack
        /// and which cigarette of it this is, never at random. The roll is a hash of the pack's item id and the cigarette's
        /// number (GoldenKey), so it is fixed for that cigarette: every client that sees the same pack (Fika: the observed
        /// meds controller's item) agrees, re-lighting an interrupted one or reloading the profile can't reroll it, and
        /// each cigarette of a pack is its own independent roll. The debug override applies to your own player only.</summary>
        public static bool IsGolden(Item pack, bool yours)
        {
            if (yours && SmokerPlugin.ForceGolden.Value != GoldenChoice.Auto)
            {
                return SmokerPlugin.ForceGolden.Value == GoldenChoice.Golden;
            }

            if (!(pack?.TryCast<FoodDrink>() is FoodDrink food) || food.FoodDrinkComponent == null)
            {
                return false;
            }

            return IsGoldenCigarette(pack.Id.ToString(), food.FoodDrinkComponent.HpPercent);
        }

        /// <summary>The production decision without the game objects (tests drive it with the pack resource the game
        /// keeps): the pack's id and its resource (HpPercent, in cigarettes) when the cigarette is lit.</summary>
        public static bool IsGoldenCigarette(string packId, float hpPercent) =>
            hpPercent > 0f && GoldenRoll(packId, GoldenKey(hpPercent));

        /// <summary>This cigarette among all: its pack and its number in it (null when it can't be told).</summary>
        public static string CigaretteKey(Item pack) =>
            pack?.TryCast<FoodDrink>() is FoodDrink food && food.FoodDrinkComponent != null ? $"{pack.Id}:{GoldenKey(food.FoodDrinkComponent.HpPercent)}" : null;

        /// <summary>Which cigarette of the pack this is: the cigarettes left counting the one being smoked. A smoke drains
        /// the resource from k to k - (1 - SmokePatch.Margin) and the game floors it to k-1 when the smoke ends, finished
        /// or interrupted (MedEffect.Residue), so rounding up with half the margin of slack gives k at every moment of that
        /// cigarette's smoke, the last drain tick included, and k-1 for the next.</summary>
        public static int GoldenKey(float hpPercent) => (int)Math.Ceiling(hpPercent - SmokePatch.Margin * 0.5f);

        /// <summary>The roll itself: golden when the cigarette's bucket is 0.</summary>
        public static bool GoldenRoll(string packId, int key) => GoldenBucket(packId, key) == 0;

        /// <summary>The cigarette's bucket, 0..GoldenOneIn-1, evenly spread (pure, for tests): FNV-1a over "id:key" and a
        /// mixing step. 2^32 isn't a multiple of 100, which favours buckets 0..95 by 1 in 43 million: negligible.</summary>
        public static uint GoldenBucket(string packId, int key)
        {
            unchecked
            {
                var h = 2166136261u;
                foreach (var c in packId + ":" + key)
                {
                    h = (h ^ c) * 16777619u;
                }

                h ^= h >> 15;
                h *= 0x2c1b3c6du;
                h ^= h >> 12;
                return h % (uint)GoldenOneIn;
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

        /// <summary>Whether a tool may light up in this build. The two match light-ups (classic and hunting) are unfinished
        /// and held back from release: off unless the F12 Debug setting "Experimental: matches" is on AND the bundle has their
        /// clip (Joel 2026-12-05: builds leave the matches out unless he asks; author.py --with-matches puts them in). With
        /// either missing they can't be chosen, forced or count as something to light with.</summary>
        public static bool Supported(Tool tool) => Supported(tool, MatchesOn && (!IsMatch(tool) || ClipLibrary.Has(LightClip(tool))));

        /// <summary>The release default of "Experimental: matches" (the F12 entry binds it): off.</summary>
        public const bool MatchesDefault = false;

        public static bool Supported(Tool tool, bool matches) => !IsMatch(tool) || matches;

        private static bool MatchesOn => SmokerPlugin.ExperimentalMatches != null && SmokerPlugin.ExperimentalMatches.Value;

        /// <summary>Whether an item of the lighter list counts right now (an id with no animation of its own always does:
        /// it shows the disposable lighter).</summary>
        public static bool Counts(string id) => Counts(id, MatchesOn);

        public static bool Counts(string id, bool matches) => !Tools.TryGetValue(id, out var t) || Supported(t, matches);

        /// <summary>The ignition tool: the first id of the mod's lighter list (Packs.LighterIds, in its order: that order is
        /// the preference) that the player carries anywhere in their equipment and that counts (Counts: matches only with
        /// the experimental setting), as its tool kind. An id in the list with no animation of its own shows the
        /// disposable lighter; nothing usable carried (when lighters aren't required) shows the disposable lighter, as
        /// before. Nothing is consumed: lighters and matches never were.</summary>
        public static (Tool Tool, string Why) Choose(Player player, bool yours)
        {
            if (yours && SmokerPlugin.ForceTool.Value != ToolChoice.Auto)
            {
                var forced = (Tool)((int)SmokerPlugin.ForceTool.Value - 1);
                if (Supported(forced))
                {
                    return (forced, "forced in the debug settings");
                }

                SmokerPlugin.Logger.LogInfo($"Smoker: forced {forced} ignored: matches need the Debug setting \"Experimental: matches\"");
            }

            try
            {
                var carried = new HashSet<string>(player.Inventory.GetPlayerItems(EPlayerItems.Equipment).Select(i => i.TemplateId.ToString()));
                foreach (var id in Backend.Config.Packs.LighterIds)
                {
                    if (carried.Contains(id) && Counts(id))
                    {
                        return Tools.TryGetValue(id, out var t) ? (t, $"carries {id}") : (Tool.Disposable, $"carries {id} (no animation of its own)");
                    }
                }
            }
            catch (System.Exception ex)
            {
                return (Tool.Disposable, $"inventory unreadable ({ex.Message})");
            }

            return (Tool.Disposable, "no supported lighter carried");
        }

        /// <summary>Real seconds the golden light-up's reveal and toss add (tools/clips/golden.py LENGTH, 8.30 clip s, at
        /// the animation pace, plus a margin; it assumed 0.85 as the slowest while F12 allows 0.6): the game's use time is lengthened by this much so the
        /// smoking after the light-up is as long as a normal cigarette's.</summary>
        public static float GoldenExtraSeconds(float pace) => (8.30f - GoldenCut) / Math.Max(pace, 0.6f) + 0.3f;

        /// <summary>The reveal's opening (the hand letting go) that a golden light-up behind a pack skips (pack.py GOLD_CUT).</summary>
        public const float GoldenCut = 0.60f;

        /// <summary>The pack startup's clip seconds in front of every light-up (tools/clips/pack.py STOWED: copy it here after
        /// changing it; PackShapeTests checks the two agree).</summary>
        public const float PackSeconds = 4.133333f;

        /// <summary>The same for the other pack start, the hand pulling it out (pack.py PULL_STOWED).</summary>
        public const float PullSeconds = 5.333333f;

        /// <summary>The same for the last cigarette's start (pack.py LAST_STOWED): the mouth start, then the empty pack crumpled and
        /// thrown before the light-up.</summary>
        public const float LastSeconds = 4.673333f;

        /// <summary>How much longer a smoke's use runs for the pack startup (game seconds at this pace).</summary>
        public static float PackExtraSeconds(float pace, bool pull = false, bool last = false) =>
            (last ? LastSeconds : pull ? PullSeconds : PackSeconds) / Math.Max(pace, 0.6f);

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
