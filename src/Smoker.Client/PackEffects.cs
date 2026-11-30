using System;
using Comfort.Common;
using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using JsonType;

namespace Smoker.Client
{
    /// <summary>What a pack's inspect window and tooltips say. The server describes the whole pack (its use time, energy,
    /// hydration and painkiller are a pack's worth, spread over every cigarette), but one use smokes one cigarette: each
    /// figure is shown for one. The buzz (a stimulator buff set the client applies itself, RaidTracker) is listed too, so
    /// it shows with the game's own stimulant rows.</summary>
    [HarmonyPatch(typeof(FoodDrink), MethodType.Constructor, typeof(string), typeof(FoodDrinkTemplate))]
    internal static class PackEffects
    {
        [HarmonyPostfix]
        private static void Postfix(FoodDrink __instance)
        {
            if (!SmokePatch.IsPack(__instance) || __instance.HealthEffectsComponent == null)
            {
                return;
            }

            var perPack = __instance.FoodDrinkComponent?.MaxResource ?? 0f;
            if (perPack > 1f)
            {
                foreach (var attribute in __instance.Attributes)
                {
                    ShowOne(attribute, __instance.HealthEffectsComponent, perPack);
                }
            }

            ListBuzz(__instance);
        }

        /// <summary>One attribute row rewritten for a single cigarette, if it is one the pack's total scales.</summary>
        private static void ShowOne(ItemAttribute row, HealthEffectsComponent pack, float perPack)
        {
            if (row.Id is EItemAttributeId id && id == EItemAttributeId.UseTime)
            {
                var seconds = (pack.UseTime / perPack).ToString("0.#");
                Show(row, () => seconds + "sec".Localized(), () => "USE TIME".Localized() + " " + seconds + "sec".Localized());
            }
            else if (row.Id is EHealthFactorType factor && pack.HealthEffects != null && pack.HealthEffects.TryGetValue(factor, out var total))
            {
                var one = new HealthEffectSpecification { Delay = total.Delay, Duration = total.Duration / perPack, Value = total.Value / perPack };
                row.Base = () => one.Value;
                Show(row, () => one.GetStringValue(), () => one.GetFullStringValue(row.Name));
            }
            else if (row.Id is EDamageEffectType damage && pack.DamageEffects != null && pack.DamageEffects.TryGetValue(damage, out var whole))
            {
                var one = new DamageEffectSpecification
                {
                    Delay = whole.Delay,
                    Duration = whole.Duration / perPack,
                    FadeOut = whole.FadeOut,
                    Cost = whole.Cost,
                    HealthPenaltyMin = whole.HealthPenaltyMin,
                    HealthPenaltyMax = whole.HealthPenaltyMax,
                };
                Show(row, () => one.GetStringValue(), () => one.GetFullStringValue(row.Name));
            }
        }

        private static void Show(ItemAttribute row, Func<string> value, Func<string> full)
        {
            row.StringValue = value;
            row.FullStringValue = full;
        }

        /// <summary>The buzz as the item's stimulator rows: the variant's own buff set, else the standard one, if the game's
        /// globals know it (the server registers every set).</summary>
        private static void ListBuzz(FoodDrink pack)
        {
            if (!string.IsNullOrEmpty(pack.HealthEffectsComponent.StimulatorBuffs) || !Singleton<GlobalConfiguration>.Instantiated)
            {
                return;
            }

            var set = Backend.VariantOf(pack.TemplateId.ToString())?.BuffSet;
            if (string.IsNullOrEmpty(set))
            {
                set = RaidTracker.StandardBuzz;
            }

            var known = Singleton<GlobalConfiguration>.Instance.Health?.Effects?.Stimulator?.Buffs;
            if (known != null && known.ContainsKey(set))
            {
                new StimulatorBuffsComponent(pack, new NamedBuffSet(set)).SetupStimulatorBuffsAttributes(pack);
            }
        }

        /// <summary>The template the game's stimulator component reads its buff set's name from.</summary>
        private sealed class NamedBuffSet : IStimulatorBuffsComponentTemplate
        {
            public NamedBuffSet(string name) => StimulatorBuffs = name;

            public string StimulatorBuffs { get; }
        }
    }
}
