using EFT;
using HarmonyLib;

namespace Smoker.Client
{
    /// <summary>What a smoke in the hands (the game's meds use of the pack) no longer stops you doing (Joel 2026-12-06): opening doors,
    /// and any other interaction (taking an item off the ground, a switch); getting up from prone. The game blocks both for every meds
    /// use (MedsController.CanInteract is false; MovementContext.CanStandAt refuses prone + UsingMeds). Your own player, a pack only:
    /// real meds keep the game's rules.</summary>
    internal static class SmokingFreedom
    {
        /// <summary>The player is smoking a pack in the hands (not armed: then the weapon has the hands and none of this applies).</summary>
        internal static bool Smoking(Player player) =>
            player != null && player.IsYourPlayer && player.HandsController is Player.MedsController mc && mc.Item != null && SmokePatch.IsPack(mc.Item);
    }

    [HarmonyPatch(typeof(Player.MedsController), nameof(Player.MedsController.CanInteract))]
    internal static class SmokingInteractPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Player.MedsController __instance, ref bool __result)
        {
            if (!__result && __instance != null && SmokingFreedom.Smoking(__instance._player) && ReferenceEquals(__instance._player.HandsController, __instance))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(MovementContext), nameof(MovementContext.CanStandAt))]
    internal static class SmokingStandPatch
    {
        [HarmonyPrefix]
        private static void Prefix(MovementContext __instance, Player ____player, out bool __state)
        {
            __state = false;
            if (__instance != null && __instance.IsInPronePose && (__instance._physicalCondition & EPhysicalCondition.UsingMeds) != 0 &&
                SmokingFreedom.Smoking(____player))
            {
                __instance._physicalCondition &= ~EPhysicalCondition.UsingMeds;     // (for this one test: the rest of it still applies)
                __state = true;
            }
        }

        [HarmonyPostfix]
        private static void Postfix(MovementContext __instance, bool __state)
        {
            if (__state)
            {
                __instance._physicalCondition |= EPhysicalCondition.UsingMeds;
            }
        }
    }
}
