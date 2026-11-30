using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    [HarmonyPatch(typeof(ActiveHealthController), nameof(ActiveHealthController.DoMedEffect))]
    internal static class SmokePatch
    {
        internal const float Margin = 0.001f;

        public static bool IsPack(Item item) => item is FoodDrink && Backend.PackIds.Contains(item.TemplateId.ToString());

        /// <summary>The pack whose smoke your player is starting, only while DoMedEffect runs: the one moment the game reads
        /// UseTime to time a smoke. Anywhere else UseTime is the item's displayed "USE TIME" (inspect, hover), which must
        /// not give the golden cigarette away.</summary>
        internal static Item Starting;

        [HarmonyPrefix]
        private static void Prefix(ActiveHealthController __instance, Item item, ref float? amount)
        {
            if (!(item is FoodDrink food) || !IsPack(item) || __instance.Player == null || !__instance.Player.IsYourPlayer)
            {
                return;
            }

            Starting = item;

            var component = food.FoodDrinkComponent;
            if (component.MaxResource <= 0f || component.HpPercent <= 0f)
            {
                return;
            }

            var cigarette = Mathf.Min(1f, component.HpPercent);
            amount = (cigarette > Margin * 2f ? cigarette - Margin : cigarette) / component.MaxResource;
        }

        [HarmonyFinalizer]
        private static void Finalizer() => Starting = null;
    }

    /// <summary>Left or right click while the hands smoke (MedsInputTranslator is the only caller): the cigarette is thrown away
    /// at once, not when the game's own cancel comes round 0.6 s later. The game's cancel still runs. Weapon keys don't come
    /// through here: they take the hands as they always did.</summary>
    [HarmonyPatch(typeof(Player.MedsController), nameof(Player.MedsController.Remove))]
    internal static class PutOutPatch
    {
        [HarmonyPrefix]
        private static void Prefix(Player.MedsController __instance)
        {
            var live = SmokeEvents.Live;
            if (live != null && ReferenceEquals(live.Controller, __instance) && live.Owner != null && live.Owner.IsYourPlayer)
            {
                live.CancelByPlayer();
            }
        }
    }

    /// <summary>The game lowering the hands while they are throwing the cigarette away: held until the toss plays
    /// (SmokeEvents.HoldsActive), at most SmokeEvents' own limit.</summary>
    [HarmonyPatch(typeof(ObjectInHandsAnimator), nameof(ObjectInHandsAnimator.SetActiveParam))]
    internal static class HoldActivePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(ObjectInHandsAnimator __instance, bool active) =>
            active || SmokeEvents.Live == null || !SmokeEvents.Live.HoldsActive(__instance);
    }

    /// <summary>"Use" on food opens the game's how-much slider; a pack always smokes one cigarette, so skip the
    /// dialog and light one straight away. Other food and drink keep the slider.</summary>
    [HarmonyPatch(typeof(ItemUiContext), nameof(ItemUiContext.ShowSplitMenuDialog))]
    internal static class OneCigarettePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(IHealthController healthController, FoodDrink foodDrink)
        {
            if (healthController == null || foodDrink == null || !SmokePatch.IsPack(foodDrink))
            {
                return true;
            }

            var component = foodDrink.FoodDrinkComponent;
            if (component.MaxResource <= 0f)
            {
                return true;
            }

            // the same call the dialog makes for "1" (SmokePatch then trims it to exactly one cigarette)
            healthController.ApplyItem(foodDrink, EBodyPart.Common, 1f / component.MaxResource);
            return false;
        }
    }

    /// <summary>The smoke's length: the game spreads one cigarette's use over HealthEffectsComponent.UseTime x the
    /// amount (one cigarette = 1/MaxResource of the pack), so a pack's use time is the setting x the pack size. The
    /// energy, hydration and pack resource are spread over that time with the same totals, and the effects apply
    /// once (afterUse), however many drags the animation fills it with.</summary>
    [HarmonyPatch(typeof(HealthEffectsComponent), nameof(HealthEffectsComponent.UseTime), MethodType.Getter)]
    internal static class SmokeDurationPatch
    {
        [HarmonyPostfix]
        private static void Postfix(HealthEffectsComponent __instance, ref float __result)
        {
            var seconds = SmokerPlugin.SmokeSeconds != null ? SmokerPlugin.SmokeSeconds.Value : 0f;
            if (!(__instance.Item is FoodDrink food) || !SmokePatch.IsPack(food))
            {
                return;
            }

            var n = food.FoodDrinkComponent != null ? food.FoodDrinkComponent.MaxResource : 0f;
            if (n <= 0f)
            {
                return;
            }

            if (seconds > 0f)
            {
                __result = seconds * n;
            }

            // a variant's own burn rate (gameplay.durationScale), over whichever length applies; the server already scaled
            // its own use time, so only the client's setting is scaled here
            var scale = Backend.VariantOf(food.TemplateId.ToString())?.DurationScale;
            if (seconds > 0f && scale is float k && k > 0f)
            {
                __result *= k;
            }

            // experimental armed smoking: the use only has to outlast the light-up (SmokeEvents.SmokerHandoff then ends it a
            // moment after the hand-over); the smoke itself burns on in ArmedSmoke for the full length above
            if (ReferenceEquals(SmokePatch.Starting, food) && ArmedSmoke.IsPlanned(food))
            {
                __result = ArmedSmoke.PlannedUseSeconds(SmokerPlugin.Pace != null ? SmokerPlugin.Pace.Value : 0.9f) * n;
            }

            // the golden cigarette's reveal and twirl run inside the light-up: its use is that much longer (per cigarette,
            // so x the pack size like the rest), or the game would end the smoke that much sooner. Only when the smoke
            // starts (SmokePatch.Starting): the inspect window's USE TIME reads this too and would show which is golden.
            if (ReferenceEquals(SmokePatch.Starting, food) && Ignition.IsGolden(food, true))
            {
                __result += Ignition.GoldenExtraSeconds(SmokerPlugin.Pace != null ? SmokerPlugin.Pace.Value : 0.9f) * n;
            }
        }
    }
}
