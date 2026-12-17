using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using System.Collections.Generic;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>A cigarette's stimulator buffs (the server's gameplay.effects, globals "Buffs_smoker_...") last what the server wrote,
    /// for every cigarette. The game hands a food item's stimulator the use's Amount as its strength (MedEffect.Residue), and a
    /// stimulator multiplies each buff's duration by its strength (EffectsSettings.GetPersonalBuffSettings, EFT 0.16.9): one cigarette
    /// of a 20-pack is 1/20 of the pack, so a 5-minute buff would have lasted 15 s. Here a cigarette's stimulator is at full strength:
    /// its own buffs as written, and a second cigarette of the same pack while they last refreshes them to one full duration again
    /// (Buff.IncreaseBySameBuff caps at the original), never more. Only our buffs (by name): every other stimulator is untouched.</summary>
    internal static class StimStrength
    {
        public const string BuffsPrefix = "Buffs_smoker_";

        internal static bool Ours(string buffsName) => buffsName != null && buffsName.StartsWith(BuffsPrefix, StringComparison.Ordinal);

        internal sealed class AddedPatch : SmokerPatch
        {
            protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(ActiveHealthController.Stimulator), nameof(ActiveHealthController.Stimulator.Added));

            [PatchPostfix]
            private static void Postfix(ActiveHealthController.Stimulator __instance)
            {
                try
                {
                    if (!Ours(__instance.Name) || __instance.ActiveBuffs == null)
                    {
                        return;
                    }

                    var settings = ActiveHealthController.Effect.EffectsSettings.Stimulator;
                    for (var i = 0; i < __instance.ActiveBuffs.Length; i++)
                    {
                        if (__instance.ActiveBuffs[i]?.TryCast<ActiveHealthController.Stimulator.Buff>() is ActiveHealthController.Stimulator.Buff buff)
                        {
                            buff.Settings = settings.GetPersonalBuffSettings(__instance.Name, i, __instance.HealthController._skills, 1f);
                        }
                    }
                }
                catch (Exception ex)
                {
                    SmokerPlugin.Logger.LogError($"Smoker: a cigarette's effects keep the game's length: {ex.Message}");
                }
            }
        }

        internal sealed class SameOnePatch : SmokerPatch
        {
            protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(ActiveHealthController.Stimulator), nameof(ActiveHealthController.Stimulator.UpdateWithSameOne));

            [PatchPrefix]
            private static void Prefix(ActiveHealthController.Stimulator __instance, ref float strength)
            {
                if (Ours(__instance.Name))
                {
                    strength = 1f;
                }
            }
        }
    }

    /// <summary>Slower energy drain after a cigarette (the server's effect energyDrain): the game has no such effect (its
    /// EnergyRate buffs add or take a fixed amount a second whatever the drain is), so this scales the game's own passive drain,
    /// Existence.GetEnergyDamage (energy lost a second; EFT 0.16.9), on your player while it lasts. Food, drinks, stims, sprinting
    /// and every other change of energy are untouched.
    /// Rules: given once the cigarette is lit (weapon up: its use's natural end at the handoff; weapon down: LightEffects at the light-up;
    /// never a smoke cancelled before it was lit), once per
    /// cigarette. One dose per pack kind: another cigarette of the same kind starts its time again (never adds up). Different kinds
    /// don't add up either: the strongest dose in effect applies. At most 90% slower (the server refuses more), so the drain can
    /// never stop or turn into a gain. Everything ends with the raid: nothing is saved, no modifier outlives it.</summary>
    internal static class EnergyDrain
    {
        public const float MaxPercent = 90f;

        internal sealed class Dose
        {
            public string Kind;
            public float Percent;
            public float Start;
            public float End;
        }

        private static readonly List<Dose> Doses = new List<Dose>();
        private static ActiveHealthController _health;
        private static bool _wasActive;

        /// <summary>A lit cigarette of this pack on your player, at this time (Time.time).</summary>
        public static void Smoked(Item pack, ActiveHealthController health, float now)
        {
            var v = pack == null ? null : Backend.VariantOf(pack.TemplateId);
            if (v?.EnergyDrainPercent == null || v.EnergyDrainDuration == null || health == null)
            {
                return;
            }

            if (!Il2CppHelpers.Same(health, _health))
            {
                Clear();
                _health = health;
            }

            Add(Doses, v.VariantId, v.EnergyDrainPercent.Value, v.EnergyDrainDelay ?? 0f, v.EnergyDrainDuration.Value, now);
            SmokerPlugin.Logger.LogInfo($"Smoker: energy drains {v.EnergyDrainPercent:0.#}% slower for {v.EnergyDrainDuration:0} s" +
                                     (v.EnergyDrainDelay > 0 ? $" from {v.EnergyDrainDelay:0} s on" : "") + $" ({v.VariantId})");
        }

        /// <summary>Adds a dose by the rules above (pure, for tests): the same kind's dose is replaced, a new kind joins.</summary>
        internal static void Add(List<Dose> doses, string kind, float percent, float delay, float duration, float now)
        {
            doses.RemoveAll(d => d.Kind == kind || d.End <= now);
            var start = now + UMath.Max(0f, delay);
            doses.Add(new Dose { Kind = kind, Percent = UMath.Clamp(percent, 0f, MaxPercent), Start = start, End = start + UMath.Max(0f, duration) });
        }

        /// <summary>The drain multiplier at this time (pure, for tests): 1 with no dose in effect, else 1 - the strongest dose.</summary>
        internal static float Factor(List<Dose> doses, float now)
        {
            var strongest = 0f;
            foreach (var d in doses)
            {
                if (now >= d.Start && now < d.End && d.Percent > strongest)
                {
                    strongest = d.Percent;
                }
            }

            return 1f - UMath.Clamp(strongest, 0f, MaxPercent) / 100f;
        }

        /// <summary>The player whose energy the doses slow (null: none).</summary>
        internal static ActiveHealthController Health => _health;

        /// <summary>The dose in effect now (the strongest; the latest end among equals), for the status icon.</summary>
        internal static Dose Current(float now) => Current(Doses, now);

        // (a loop, not Doses.All(lambda): the drain patch runs on every health tick, and the lambda's closure was made on each)
        private static bool AllOver(float now)
        {
            foreach (var d in Doses)
            {
                if (d.End > now)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Pure, for tests.</summary>
        internal static Dose Current(List<Dose> doses, float now)
        {
            Dose best = null;
            foreach (var d in doses)
            {
                if (now >= d.Start && now < d.End && d.Percent > 0f &&
                    (best == null || d.Percent > best.Percent || d.Percent == best.Percent && d.End > best.End))
                {
                    best = d;
                }
            }

            return best;
        }

        /// <summary>The raid ended (or another player is yours): every dose goes.</summary>
        public static void Clear()
        {
            if (Doses.Count > 0 || _wasActive)
            {
                SmokerPlugin.Logger.LogInfo("Smoker: slower energy drain cleared");
            }

            Doses.Clear();
            _health = null;
            _wasActive = false;
        }

        internal sealed class DrainPatch : SmokerPatch
        {
            protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(ActiveHealthController.Existence), nameof(ActiveHealthController.Existence.GetEnergyDamage));

            [PatchPostfix]
            private static void Postfix(ActiveHealthController.Existence __instance, ref float __result)
            {
                if (_health == null || Doses.Count == 0 || !Il2CppHelpers.Same(__instance.HealthController, _health))
                {
                    return;
                }

                var now = Time.time;
                var factor = Factor(Doses, now);
                var active = factor < 1f;
                if (active != _wasActive)
                {
                    _wasActive = active;
                    SmokerPlugin.Logger.LogInfo(active ? $"Smoker: slower energy drain on (x{factor:0.##})" : "Smoker: slower energy drain over");
                }

                if (AllOver(now))
                {
                    Doses.Clear();
                }

                __result *= factor;
            }
        }
    }
}
