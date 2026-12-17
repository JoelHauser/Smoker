using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using JsonType;

namespace Smoker.Client
{
    /// <summary>What a pack's inspect window and tooltips say. The server describes the whole pack (its use time, energy,
    /// hydration and painkiller are a pack's worth, spread over every cigarette), but one use smokes one cigarette: each
    /// figure is shown for one.</summary>
    internal sealed class PackEffects : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredConstructor(typeof(FoodDrink), new System.Type[] { typeof(string), typeof(FoodDrinkTemplate) });

        [PatchPostfix]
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
                    ShowOne(attribute, __instance.HealthEffectsComponent, perPack, __instance.TemplateId.ToString());
                }
            }
        }

        /// <summary>One attribute row rewritten for a single cigarette, if it is one the pack's total scales.</summary>
        private static void ShowOne(ItemAttribute row, HealthEffectsComponent pack, float perPack, string templateId)
        {
            if (Il2CppHelpers.IsEnum<EItemAttributeId>(row.Id, out var id) && id == EItemAttributeId.UseTime)
            {
                var seconds = SmokeDurationPatch.BaseSeconds(templateId, pack.UseTime / perPack).ToString("0.#");
                Show(row, () => seconds + "sec".Localized(), () => "USE TIME".Localized() + " " + seconds + "sec".Localized());
            }
            else if (Il2CppHelpers.IsEnum<EHealthFactorType>(row.Id, out var factor) && pack.HealthEffects != null && pack.HealthEffects.TryGetValue(factor, out var total))
            {
                var one = new HealthEffectSpecification { Delay = total.Delay, Duration = total.Duration / perPack, Value = total.Value / perPack };
                row.Base = Il2CppHelpers.Fn(() => one.Value);
                Show(row, () => one.GetStringValue(), () => one.GetFullStringValue(row.Name));
            }
            else if (Il2CppHelpers.IsEnum<EDamageEffectType>(row.Id, out var damage) && pack.DamageEffects != null && pack.DamageEffects.TryGetValue(damage, out var whole))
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
            row.StringValue = Il2CppHelpers.Fn(value);
            row.FullStringValue = Il2CppHelpers.Fn(full);
        }

    }
}
