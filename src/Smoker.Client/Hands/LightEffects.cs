using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using System.Runtime.CompilerServices;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Weapon down: the cigarette's effects all come at the light-up (SmokeEvents.SmokerHandoff), as they do with the weapon up,
    /// so smoking on is a choice: put it out or throw it away early and nothing is lost (Joel, 2026-12-08: "apply all buffs / debuffs after
    /// the animation starts, the user shouldn't have to smoke the whole thing"). Before 2026-12-08 the game gave energy and water over the
    /// whole use and everything else (pain relief, stimulator buffs, cures, the slower energy drain) only to a use that ran its course.
    ///
    /// How (EFT 0.16.9, MedEffect decompiled 2026-12-08): the energy and water not yet given go in at once and the use's per-second share is
    /// zeroed; the residue's uninterrupted part (cures, pain relief, the pack's stimulator) is played here, as MedEffect.Residue plays it
    /// for food. When the use then ends, however it ends, its residue runs as an interrupted one (nothing a second time, and the
    /// energy and water it gave are kept: the gained counters are zeroed so the game's undo for a use cut short in its first moments
    /// takes nothing back). The pack's resource is the game's as before: one cigarette, floored at the end.</summary>
    internal static class LightEffects
    {
        // (the uses already given: a residue that finds its use here runs as interrupted; weak keys, so a lost use is no leak)
        private static readonly ConditionalWeakTable<ActiveHealthController.MedEffect, object> Given =
            new ConditionalWeakTable<ActiveHealthController.MedEffect, object>();

        internal static bool WasGiven(ActiveHealthController.MedEffect med) => med != null && Given.TryGetValue(med, out _);

        /// <summary>What is still due of a use's total (pure, for tests): the total less what was given; nothing once the two
        /// have parted signs (the total was reached, or the game turned it).</summary>
        internal static float Rest(float total, float gained)
        {
            var rest = total - gained;
            return Math.Sign(rest) == Math.Sign(total) ? rest : 0f;
        }

        /// <summary>Gives the running use's effects now. Once per use; false when it was given already or there is nothing to give.</summary>
        public static bool Give(ActiveHealthController.MedEffect med, ActiveHealthController health)
        {
            if (med == null || health == null || WasGiven(med) || med.State != EEffectState.Started)
            {
                return false;
            }

            Given.Add(med, null);

            var energy = Rest(med._energyPoints, med._energyGainedByEffect);
            var water = Rest(med._hydrationPoints, med._hydrationGainedByEffect);
            med._energyPoints = 0f;
            med._hydrationPoints = 0f;
            if (energy > 0f)
            {
                energy = UMath.Min(energy, health.Energy.Maximum - health.Energy.Current);
            }

            if (water > 0f)
            {
                water = UMath.Min(water, health.Hydration.Maximum - health.Hydration.Current);
            }

            if (!energy.IsZero())
            {
                health.ChangeEnergy(energy);
            }

            if (!water.IsZero())
            {
                health.ChangeHydration(water);
            }

            try
            {
                Residue(med, health);
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogError($"Smoker: weapon down: the cigarette's effects at the light-up: {ex}");
            }

            SmokerPlugin.Logger.LogInfo($"Smoker: weapon down: the cigarette's effects given at the light-up (energy {energy:0.##}, water {water:0.##})");
            return true;
        }

        /// <summary>MedEffect.Residue's uninterrupted part for food (no medkit): its cures, pain relief and stimulator.</summary>
        private static void Residue(ActiveHealthController.MedEffect med, ActiveHealthController health)
        {
            var effects = med._healthEffects;
            if (effects == null)
            {
                return;
            }

            var item = med.MedItem;
            var amount = med.Amount;
            // IL2CPP: the event's delegate is an interop member (no field to reflect on); raised as the game raises it
            var done = health.HealerDoneEventField;
            if (effects.DamageEffects != null)
            {
                foreach (var type in HealthHelper.DamageEffectTypes)
                {
                    if (!effects.DamageEffects.TryGetValue(type, out var damage))
                    {
                        continue;
                    }

                    ActiveHealthController.Effect added = null;
                    ActiveHealthController.Effect removed = null;
                    var restored = false;
                    switch (type)
                    {
                        case EDamageEffectType.HeavyBleeding:
                            removed = health.ResidueEffect<ActiveHealthController.HeavyBleeding>(med.BodyPart);
                            break;
                        case EDamageEffectType.LightBleeding:
                            removed = health.ResidueEffect<ActiveHealthController.LightBleeding>(med.BodyPart);
                            break;
                        case EDamageEffectType.Fracture:
                            removed = health.ResidueEffect<ActiveHealthController.Fracture>(med.BodyPart);
                            break;
                        case EDamageEffectType.Contusion:
                            removed = health.ResidueEffect<ActiveHealthController.Contusion>(EBodyPart.Head);
                            break;
                        case EDamageEffectType.Intoxication:
                            removed = health.ResidueEffect<ActiveHealthController.Intoxication>(ActiveHealthController.Intoxication.DefaultBodyPart);
                            break;
                        case EDamageEffectType.LethalIntoxication:
                            removed = health.ResidueEffect<ActiveHealthController.LethalIntoxication>(ActiveHealthController.LethalIntoxication.DefaultBodyPart);
                            break;
                        case EDamageEffectType.RadExposure:
                            removed = health.ResidueEffect<ActiveHealthController.RadExposure>(EBodyPart.Stomach);
                            break;
                        case EDamageEffectType.Pain:
                            var settings = damage;
                            added = health.AddStackableEffect<ActiveHealthController.PainKiller>(EBodyPart.Head, item, amount, settings.Delay,
                                health._skills.ImmunityPainKiller.Apply(settings.Duration * amount), settings.FadeOut,
                                x => x.StoreValues(item.TemplateId, settings.Duration));
                            break;
                        case EDamageEffectType.DestroyedPart:
                            restored = health.RestoreBodyPart(med.BodyPart,
                                UnityEngine.Random.Range(damage.HealthPenaltyMin, damage.HealthPenaltyMax) / 100f);
                            break;
                    }

                    if (added != null)
                    {
                        health.NetworkSyncHealerDone(added);
                        done?.Invoke(added.Cast<IHealthEffect>());
                    }

                    if (removed != null || restored)
                    {
                        health.NetworkSyncHealerDone(removed);
                        done?.Invoke(removed?.Cast<IHealthEffect>());
                    }
                }
            }

            if (!string.IsNullOrEmpty(effects.StimulatorBuffs))
            {
                var buffs = effects.StimulatorBuffs;
                health.AddStackableEffect<ActiveHealthController.Stimulator>(EBodyPart.Head, item, amount, null, null, null,
                    e => e.StoreValues(buffs, item.TemplateId, EBodyPart.Head));
            }
        }

        internal sealed class ResiduePatch : SmokerPatch
        {
            protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(ActiveHealthController.MedEffect), nameof(ActiveHealthController.MedEffect.Residue));

            [PatchPrefix]
            private static void Prefix(ActiveHealthController.MedEffect __instance)
            {
                if (!WasGiven(__instance))
                {
                    return;
                }

                Given.Remove(__instance);
                __instance._interrupted = true;              // (nothing a second time; RaidTracker reads the same flag)
                __instance._energyGainedByEffect = 0f;       // (kept: the undo of a use cut short takes back only what these say)
                __instance._hydrationGainedByEffect = 0f;
            }
        }
    }
}
