using System;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using HarmonyLib;

namespace Smoker.Client
{
    /// <summary>A smoke cut short while its cigarette was still in the pack (a cancel, the mouth covered, the hands taken during the pack
    /// start) puts the cigarette back: the pack keeps it. The game's MedEffect.Residue floors the pack's resource whether the use finished or
    /// was interrupted (EFT 0.16.9, decompiled 2026-12-04), so the little drained before the cigarette left the pack cost a whole one
    /// while the hands showed it going back in. Your own player only (SmokePatch records the start).</summary>
    internal static class PackRefund
    {
        private static Item _pack;
        private static float _start;
        private static bool _inPack;

        /// <summary>SmokePatch, as the game applies the pack: its resource before any of it is drained, the cigarette still in it. Only
        /// when our hands play this smoke (tracked: SmokeEvents says when the cigarette leaves the pack); the game's own snack animation
        /// (no bundle) costs what the game says.</summary>
        public static void Started(Item pack, float hpPercent, bool tracked)
        {
            _pack = pack;
            _start = hpPercent;
            _inPack = pack != null && tracked;
        }

        /// <summary>The cigarette has left the pack (or the light-up has none: an old bundle), or the smoke is past its light-up: from here
        /// an interrupted use costs it as before.</summary>
        public static void Left(Item pack)
        {
            if (pack == null || ReferenceEquals(pack, _pack))
            {
                _inPack = false;
            }
        }

        /// <summary>The resource the residue should floor (pure, for tests): the start, never less, when the use was interrupted with the
        /// cigarette still in the pack; otherwise what the use left.</summary>
        internal static float Kept(float now, float start, bool interrupted, bool inPack) =>
            interrupted && inPack ? Math.Max(now, start) : now;

        [HarmonyPatch(typeof(ActiveHealthController.MedEffect), nameof(ActiveHealthController.MedEffect.Residue))]
        private static class ResiduePatch
        {
            [HarmonyPrefix]
            private static void Prefix(ActiveHealthController.MedEffect __instance)
            {
                if (_pack == null || !ReferenceEquals(__instance.MedItem, _pack))
                {
                    return;
                }

                var food = __instance._foodDrink;
                var inPack = _inPack;
                _pack = null;               // (one use, one residue)
                _inPack = false;
                if (food == null)
                {
                    return;
                }

                var kept = Kept(food.HpPercent, _start, __instance._interrupted, inPack);
                if (kept > food.HpPercent)
                {
                    SmokerPlugin.Log.LogInfo($"Smoker: the cigarette went back in the pack: {food.HpPercent:0.###} -> {kept:0.###} left");
                    food.HpPercent = kept;  // (the residue floors it and tells the network, as it always does)
                }
            }
        }
    }
}
