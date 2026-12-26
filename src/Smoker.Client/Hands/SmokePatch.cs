using EFT;
using EFT.HealthSystem;
using EFT.InputSystem;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>A smoke starting: the game is about to apply the pack (DoMedEffect) for your player. It takes exactly one
    /// cigarette, whatever amount the caller asked for, and marks the pack as the one starting for SmokeDurationPatch.</summary>
    [HarmonyPatch(typeof(ActiveHealthController), nameof(ActiveHealthController.DoMedEffect))]
    internal static class SmokePatch
    {
        /// <summary>Taken off the one cigarette asked for, so the float sum of the pack's resource never rounds down past a
        /// whole cigarette (a pack of 20 used up after 19).</summary>
        internal const float Margin = 0.001f;

        public static bool IsPack(Item item) => item is FoodDrink && Backend.PackIds.Contains(item.TemplateId.ToString());

        /// <summary>The pack whose smoke your player is starting, only while DoMedEffect runs: the one moment the game reads
        /// UseTime to time a smoke. Anywhere else UseTime is the item's displayed "USE TIME" (inspect, hover), which must
        /// not give the golden cigarette away.</summary>
        internal static Item Starting;

        [HarmonyPrefix]
        private static void Prefix(ActiveHealthController __instance, Item item, ref float? amount)
        {
            if (!(item is FoodDrink pack) || !IsPack(pack) || __instance.Player == null || !__instance.Player.IsYourPlayer)
            {
                return;
            }

            Starting = pack;
            if (!ClipLibrary.TakeRoll(pack))
            {
                ClipLibrary.RollPackStart(pack);
            }
            var resource = pack.FoodDrinkComponent;
            var live = SmokeEvents.Live;
            var resume = SmokeSwitch.IsResume(pack);
            if (resume)
            {
                SmokeSwitch.Pending.Started = true;
            }

            PackRefund.Started(pack, resource.HpPercent, live != null && live.Controller != null && ReferenceEquals(live.Controller.Item, pack), resume);
            if (resource.MaxResource > 0f && resource.HpPercent > 0f)
            {
                amount = OneCigarette(resource.HpPercent, resource.MaxResource);
            }
        }

        /// <summary>The share of the pack one cigarette is: the last one (or the last part of one) as it is, otherwise one
        /// cigarette less the margin.</summary>
        internal static float OneCigarette(float left, float perPack)
        {
            var cigarette = Mathf.Min(1f, left);
            return (cigarette > Margin * 2f ? cigarette - Margin : cigarette) / perPack;
        }

        [HarmonyPostfix]
        private static void Postfix(object __result)
        {
            if (Starting != null && __result != null)
            {
                SmokeStart.Remember(Starting);
            }
        }

        [HarmonyFinalizer]
        private static void Finalizer() => Starting = null;
    }

    /// <summary>Left or right click while the hands smoke (MedsInputTranslator, and SmokeEvents' own covered-mouth end): the cigarette
    /// is thrown away at once, not when the game's own cancel comes round 0.6 s later. The game's cancel still runs, except once an armed
    /// light-up has handed the cigarette over: that use is already ending on its own (SmokerHandoff), and the game's cancel landing
    /// before it ends made it an interrupted one, the cigarette's effects never given. Weapon keys don't come through here: they take
    /// the hands as they always did.</summary>
    [HarmonyPatch(typeof(Player.MedsController), nameof(Player.MedsController.Remove))]
    internal static class PutOutPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Player.MedsController __instance)
        {
            var live = SmokeEvents.Live;
            if (live == null || !ReferenceEquals(live.Controller, __instance) || live.Owner == null || !live.Owner.IsYourPlayer)
            {
                return true;
            }

            if (live.HandedOff)
            {
                return false;
            }

            live.CancelByPlayer();
            return true;
        }
    }

    /// <summary>The game's change-scope key also cancels anything held as meds (MedsInputTranslator: ChangeScope -> Remove, EFT 0.16.9):
    /// pressed while smoking, a sight key threw the cigarette away. A smoke is put out by the clicks only; the key does nothing to it.</summary>
    [HarmonyPatch(typeof(MedsInputTranslator), nameof(MedsInputTranslator.TranslateCommand))]
    internal static class ScopeKeyPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(MedsInputTranslator __instance, ECommand command, ref InputNode.ETranslateResult __result)
        {
            var live = SmokeEvents.Live;
            if (command != ECommand.ChangeScope || live == null || live.Controller == null || !ReferenceEquals(__instance._controller, live.Controller))
            {
                return true;
            }

            __result = InputNode.ETranslateResult.Ignore;
            return false;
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

            // the armed cigarette smoked on with the weapon down (SmokeSwitch): what was left of it, plus the hands coming up for it
            if (ReferenceEquals(SmokePatch.Starting, food) && SmokeSwitch.IsResume(food))
            {
                __result = (SmokeSwitch.Pending.Seconds + SmokeEvents.ResumeRaiseSeconds) * n;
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

            // the setting is the smoke from the light on (2026-12-04): the light-up up to its lighting strike (the pack, a golden reveal, a dud
            // spark) comes on top of it, read from the very clip the hands play. Without it (an old bundle): the fixed additions below.
            var pace = SmokerPlugin.Pace != null ? SmokerPlugin.Pace.Value : 0.9f;
            var ignition = ReferenceEquals(SmokePatch.Starting, food) && seconds > 0f ? ClipLibrary.IgnitionAt(ClipLibrary.Chosen) : -1f;

            // experimental armed smoking: the use only has to outlast the light-up (SmokeEvents.SmokerHandoff then ends it a
            // moment after the hand-over); the smoke itself burns on in ArmedSmoke for the full length above
            if (ReferenceEquals(SmokePatch.Starting, food) && ArmedSmoke.IsPlanned(food))
            {
                if (CigarSmoke.Wanted(food) != null)
                {
                    // (a cigar is toasted and lit slowly: up to its own clip's handoff, its box and all)
                    __result = ArmedSmoke.PlannedUseSeconds(pace, ClipLibrary.LastEvent(ClipLibrary.Chosen, nameof(SmokeEvents.SmokerHandoff))) * n;
                    return;
                }

                __result = ArmedSmoke.PlannedUseSeconds(pace) * n;
            }
            else if (ignition > 0f)
            {
                __result += ignition / Mathf.Max(pace, 0.6f) * n;
                return;
            }

            // the golden cigarette's reveal and twirl run inside the light-up: its use is that much longer (per cigarette,
            // so x the pack size like the rest), or the game would end the smoke that much sooner. Only when the smoke
            // starts (SmokePatch.Starting): the inspect window's USE TIME reads this too and would show which is golden.
            if (ReferenceEquals(SmokePatch.Starting, food) && Ignition.IsGolden(food, true))
            {
                __result += Ignition.GoldenExtraSeconds(SmokerPlugin.Pace != null ? SmokerPlugin.Pace.Value : 0.9f) * n;
            }

            // the pack startup (the cigarette taken from the pack) runs inside every light-up: that much longer too, armed or not
            if (ReferenceEquals(SmokePatch.Starting, food) && ClipLibrary.HasPack)
            {
                __result += Ignition.PackExtraSeconds(SmokerPlugin.Pace != null ? SmokerPlugin.Pace.Value : 0.9f, ClipLibrary.Pull, ClipLibrary.Last) * n;
            }
        }
    }
}
