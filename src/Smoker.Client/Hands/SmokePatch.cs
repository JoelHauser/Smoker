using SPTushonka.Reflection.Patching;
using System.Reflection;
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
    internal sealed class SmokePatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(ActiveHealthController), nameof(ActiveHealthController.DoMedEffect));

        /// <summary>Taken off the one cigarette asked for, so the float sum of the pack's resource never rounds down past a
        /// whole cigarette (a pack of 20 used up after 19).</summary>
        internal const float Margin = 0.001f;

        public static bool IsPack(Item item) => item?.TryCast<FoodDrink>() != null && Backend.PackIds.Contains(item.TemplateId.ToString());

        /// <summary>The pack whose smoke your player is starting, only while DoMedEffect runs: the one moment the game reads
        /// UseTime to time a smoke. Anywhere else UseTime is the item's displayed "USE TIME" (inspect, hover), which must
        /// not give the golden cigarette away.</summary>
        internal static Item Starting;

        private static bool _seen;

        [PatchPrefix]
        private static void Prefix(ActiveHealthController __instance, Item item, ref Il2CppSystem.Nullable<float> amount)
        {
            if (!(item?.TryCast<FoodDrink>() is FoodDrink pack) || !IsPack(pack) || __instance.Player == null || !__instance.Player.IsYourPlayer)
            {
                return;
            }

            Starting = pack;
            if (!_seen)
            {
                _seen = true;
                SmokerPlugin.Logger.LogInfo($"Smoker: the game applies the pack through {__instance.GetIl2CppType().FullName}.DoMedEffect (use time follows the smoke)");
            }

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

            PackRefund.Started(pack, resource.HpPercent, live != null && live.Controller != null && Il2CppHelpers.Same(live.Controller.Item, pack), resume);
            if (resource.MaxResource > 0f && resource.HpPercent > 0f)
            {
                amount = OneCigarette(resource.HpPercent, resource.MaxResource);
            }
        }

        /// <summary>The share of the pack one cigarette is: the last one (or the last part of one) as it is, otherwise one
        /// cigarette less the margin.</summary>
        internal static float OneCigarette(float left, float perPack)
        {
            var cigarette = UMath.Min(1f, left);
            return (cigarette > Margin * 2f ? cigarette - Margin : cigarette) / perPack;
        }

        [PatchPostfix]
        private static void Postfix(object __result)
        {
            if (Starting != null && __result != null)
            {
                SmokeStart.Remember(Starting);
            }
        }

        [PatchFinalizer]
        private static void Finalizer() => Starting = null;
    }

    /// <summary>Left or right click while the hands smoke (MedsInputTranslator, and SmokeEvents' own covered-mouth end): the cigarette
    /// is thrown away at once, not when the game's own cancel comes round 0.6 s later. The game's cancel still runs, except once an armed
    /// light-up has handed the cigarette over: that use is already ending on its own (SmokerHandoff), and the game's cancel landing
    /// before it ends made it an interrupted one, the cigarette's effects never given. Weapon keys don't come through here: they take
    /// the hands as they always did.</summary>
    internal sealed class PutOutPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player.MedsController), nameof(Player.MedsController.Remove));

        [PatchPrefix]
        private static bool Prefix(Player.MedsController __instance)
        {
            var live = SmokeEvents.Live;
            if (live == null || !Il2CppHelpers.Same(live.Controller, __instance) || live.Owner == null || !live.Owner.IsYourPlayer)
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
    internal sealed class ScopeKeyPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(MedsInputTranslator), nameof(MedsInputTranslator.TranslateCommand));

        [PatchPrefix]
        private static bool Prefix(MedsInputTranslator __instance, ECommand command, ref InputNode.ETranslateResult __result)
        {
            var live = SmokeEvents.Live;
            if (command != ECommand.ChangeScope || live == null || live.Controller == null || !Il2CppHelpers.Same(__instance._controller, live.Controller))
            {
                return true;
            }

            __result = InputNode.ETranslateResult.Ignore;
            return false;
        }
    }

    /// <summary>The game lowering the hands while they are throwing the cigarette away: held until the toss plays
    /// (SmokeEvents.HoldsActive), at most SmokeEvents' own limit.</summary>
    internal sealed class HoldActivePatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(ObjectInHandsAnimator), nameof(ObjectInHandsAnimator.SetActiveParam));

        [PatchPrefix]
        private static bool Prefix(ObjectInHandsAnimator __instance, bool active) =>
            active || SmokeEvents.Live == null || !SmokeEvents.Live.HoldsActive(__instance);
    }

    /// <summary>"Use" on food opens the game's how-much slider; a pack always smokes one cigarette, so skip the
    /// dialog and light one straight away. Other food and drink keep the slider.</summary>
    internal sealed class OneCigarettePatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(ItemUiContext), nameof(ItemUiContext.ShowSplitMenuDialog));

        [PatchPrefix]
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
    /// SPT 5: HealthEffectsComponent.UseTime is inlined into its callers on 1.3.5 (DoMedEffect, UseTimeString, UseTimeFor), but
    /// its body is an interface call on the item's template, which stays a real call: the postfix sits there. The template has no
    /// item: the pack is told by the template id, and the smoke being started is SmokePatch.Starting when it is of this template.
    internal sealed class SmokeDurationPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(FoodDrinkTemplate), "EFT.InventoryLogic.IHealthEffectsComponentTemplate.get_UseTime");

        /// <summary>One cigarette's length as the postfix makes UseTime on 4.1: the F12 duration times the brand's burn rate, or the
        /// game's own (the server's smokeSeconds) when the duration is 0. SPT 5: reading UseTime doesn't go through the postfix on
        /// 1.3.5 (2026-12-09: a weapon-up smoke burned the server's 7.4 s, rounded to 8 s, instead of 300 s), so the places that read
        /// it for a length (the armed burn, the inspect window's USE TIME, the running use) ask this instead.</summary>
        public static float BaseSeconds(string templateId, float gameSeconds)
        {
            var seconds = SmokerPlugin.SmokeSeconds != null ? SmokerPlugin.SmokeSeconds.Value : 0f;
            if (seconds <= 0f)
            {
                return gameSeconds;
            }

            var scale = Backend.VariantOf(templateId)?.DurationScale;
            return scale is float k && k > 0f ? seconds * k : seconds;
        }
        /// <summary>The use length (seconds, one cigarette) the postfix below gives a smoke of this pack starting now, or -1 when it
        /// leaves the game's own (F12 length 0, a resumed armed smoke). SPT 5: 1.3.5 doesn't read UseTime through the patched
        /// getter when it starts the use (2026-12-09: the server's 7.4 s ended a 300 s smoke during its light-up), so SmokeEvents
        /// sets the running use to this instead (EnsureUseLength): the same length 4.1 gets from the patch.</summary>
        public static float IntendedSeconds(FoodDrink food)
        {
            var seconds = SmokerPlugin.SmokeSeconds != null ? SmokerPlugin.SmokeSeconds.Value : 0f;
            // the armed cigarette smoked on with the weapon down: what was left of it, plus the hands coming up for it, as 4.1's
            // postfix (Joel 2026-12-19: "the cig gets shorter faster": a resume kept the server's 7.4 s, burned out in ~15 s)
            if (food != null && SmokeSwitch.IsResume(food))
            {
                return SmokeSwitch.Pending.Seconds + SmokeEvents.ResumeRaiseSeconds;
            }

            if (food == null || seconds <= 0f)
            {
                return -1f;
            }

            var t = BaseSeconds(food.TemplateId.ToString(), seconds);

            var pace = SmokerPlugin.Pace != null ? SmokerPlugin.Pace.Value : 0.9f;
            // armed: as the postfix does, the light-up's planned use and then, below, the golden reveal and the pack start on top of it
            // (2026-12-09: without them the armed use was 8.7 s for a ~13 s light-up with a pack pull, it ended before the hand-off, and
            // the hand-off found no use: "smoking normally" on a use already cut short)
            if (ArmedSmoke.IsPlanned(food))
            {
                if (CigarSmoke.Wanted(food) != null)
                {
                    // (a cigar: up to its own clip's handoff, its box and all)
                    return ArmedSmoke.PlannedUseSeconds(pace, ClipLibrary.LastEvent(ClipLibrary.Chosen, nameof(SmokeEvents.SmokerHandoff)));
                }

                t = ArmedSmoke.PlannedUseSeconds(pace);
            }
            else
            {
                var ignition = ClipLibrary.IgnitionAt(ClipLibrary.Chosen);
                if (ignition > 0f)
                {
                    return t + ignition / UMath.Max(pace, 0.6f);
                }
            }

            if (Ignition.IsGolden(food, true))
            {
                t += Ignition.GoldenExtraSeconds(pace);
            }

            if (ClipLibrary.HasPack)
            {
                t += Ignition.PackExtraSeconds(pace, ClipLibrary.Pull, ClipLibrary.Last);
            }

            return t;
        }
        [PatchPostfix]
        private static void Postfix(FoodDrinkTemplate __instance, ref float __result)
        {
            var seconds = SmokerPlugin.SmokeSeconds != null ? SmokerPlugin.SmokeSeconds.Value : 0f;
            var templateId = __instance._id.ToString();
            if (!Backend.PackIds.Contains(templateId))
            {
                return;
            }

            var n = __instance.MaxResource;
            if (n <= 0f)
            {
                return;
            }

            var starting = SmokePatch.Starting;
            var food = starting != null && starting.TemplateId.ToString() == templateId ? starting : null;

            // the armed cigarette smoked on with the weapon down (SmokeSwitch): what was left of it, plus the hands coming up for it
            if (food != null && SmokeSwitch.IsResume(food))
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
            var scale = Backend.VariantOf(templateId)?.DurationScale;
            if (seconds > 0f && scale is float k && k > 0f)
            {
                __result *= k;
            }

            // the setting is the smoke from the light on (2026-12-04): the light-up up to its lighting strike (the pack, a golden reveal, a dud
            // spark) comes on top of it, read from the very clip the hands play. Without it (an old bundle): the fixed additions below.
            var pace = SmokerPlugin.Pace != null ? SmokerPlugin.Pace.Value : 0.9f;
            var ignition = food != null && seconds > 0f ? ClipLibrary.IgnitionAt(ClipLibrary.Chosen) : -1f;

            // experimental armed smoking: the use only has to outlast the light-up (SmokeEvents.SmokerHandoff then ends it a
            // moment after the hand-over); the smoke itself burns on in ArmedSmoke for the full length above
            if (food != null && ArmedSmoke.IsPlanned(food))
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
                __result += ignition / UMath.Max(pace, 0.6f) * n;
                return;
            }

            // the golden cigarette's reveal and twirl run inside the light-up: its use is that much longer (per cigarette,
            // so x the pack size like the rest), or the game would end the smoke that much sooner. Only when the smoke
            // starts (SmokePatch.Starting): the inspect window's USE TIME reads this too and would show which is golden.
            if (food != null && Ignition.IsGolden(food, true))
            {
                __result += Ignition.GoldenExtraSeconds(SmokerPlugin.Pace != null ? SmokerPlugin.Pace.Value : 0.9f) * n;
            }

            // the pack startup (the cigarette taken from the pack) runs inside every light-up: that much longer too, armed or not
            if (food != null && ClipLibrary.HasPack)
            {
                __result += Ignition.PackExtraSeconds(SmokerPlugin.Pace != null ? SmokerPlugin.Pace.Value : 0.9f, ClipLibrary.Pull, ClipLibrary.Last) * n;
            }
        }
    }
}
