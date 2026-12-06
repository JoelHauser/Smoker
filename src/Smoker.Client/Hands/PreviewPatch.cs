using System;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;

namespace Smoker.Client
{
    /// <summary>The Overall tab's character (EFT.UI.PlayerModelLoader, the menu body): CreateWeapon makes its own copy of the item in your
    /// hands; with a cigarette being smoked that is the pack's hands prefab, standing still with nothing in hand (Joel 2026-12-06: "the
    /// character model does nothing"). Dressed after the game sets it up, undressed before Clear gives it back to the pool the real hands
    /// draw from (HandsSetup.DressPreview / UndressPreview, PreviewSmoke).</summary>
    [HarmonyPatch(typeof(PlayerModelLoader))]
    internal static class PreviewPatch
    {
        private static bool _failed;

        [HarmonyPostfix]
        [HarmonyPatch(nameof(PlayerModelLoader.CreateWeapon))]
        private static void AfterCreateWeapon(PlayerModelLoader __instance, Item weapon, int layer)
        {
            if (_failed || weapon == null || !SmokePatch.IsPack(weapon))
            {
                return;
            }

            try
            {
                var poser = __instance.ModelPlayerPoser;
                var head = poser != null && poser.PBones != null && poser.PBones.Head != null ? poser.PBones.Head.Original : null;
                var prefab = __instance._weaponPrefab;
                var facing = poser != null ? poser.transform : null;
                var why = HandsSetup.DressPreview(prefab, weapon, head, facing, layer, out var waiting);
                if (why == null)
                {
                    return;
                }

                if (waiting && prefab != null && prefab._objectInstance != null)
                {
                    PreviewWait.Begin(prefab._objectInstance, prefab, weapon, head, facing, layer, why);   // (the smoke starting in the same moment)
                }
                else
                {
                    SmokerPlugin.Log.LogInfo($"Smoker: Overall tab not dressed: {why}");
                }
            }
            catch (Exception ex)
            {
                _failed = true;
                SmokerPlugin.Log.LogWarning($"Smoker: the Overall tab's character can't smoke along (off until restart): {ex}");
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(nameof(PlayerModelLoader.Clear))]
        private static void BeforeClear(PlayerModelLoader __instance)
        {
            try
            {
                HandsSetup.UndressPreview(__instance._weaponPrefab);
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: the Overall tab's character couldn't be undressed: {ex.Message}");
            }
        }
    }
}
