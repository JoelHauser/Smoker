using SPTushonka.Reflection.Patching;
using System.Reflection;
using System;
using AnimationSystem;
using Comfort.Common;
using EFT;
using EFT.AssetsManager;
using EFT.InventoryLogic;
using EFT.UI;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The Overall tab's character (EFT.UI.PlayerModelLoader, the menu body) while you smoke with no weapon up (Joel 2026-12-06:
    /// "the character model does nothing"). CreateWeapon makes its item with ObjectsFactory.CreateItem, which for a food item is the
    /// loot model, not a hands prefab: no WeaponPrefab, so the menu body holds nothing at all (client 25's log: "the preview's hands prefab
    /// has no object"). So we make the pack's hands prefab the way the game makes the real one (CreateItemUsablePrefab, as
    /// ItemHandsController does), set it up as CreateWeapon sets up a weapon's, and dress it (HandsSetup.DressPreview, PreviewSmoke).
    /// Undressed before Clear gives it back to the pool the real hands draw from.</summary>
    internal static class PreviewPatch
    {
        /// <summary>PlayerModelLoader.CreateWeapon: the menu body's weapon made (SPT 5: ModulePatch, one class per target).</summary>
        internal sealed class CreateWeaponPatch : SmokerPatch
        {
            protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(PlayerModelLoader), nameof(PlayerModelLoader.CreateWeapon));

            [PatchPostfix]
            private static void Postfix(PlayerModelLoader __instance, Item weapon, int layer, bool animateWeapon) =>
                AfterCreateWeapon(__instance, weapon, layer, animateWeapon);
        }

        /// <summary>PlayerModelLoader.Clear: the menu body's weapon given back.</summary>
        internal sealed class ClearPatch : SmokerPatch
        {
            protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(PlayerModelLoader), nameof(PlayerModelLoader.Clear));

            [PatchPrefix]
            private static void Prefix(PlayerModelLoader __instance) => BeforeClear(__instance);
        }

        private static bool _failed;

        private static void AfterCreateWeapon(PlayerModelLoader __instance, Item weapon, int layer, bool animateWeapon)
        {
            if (!_failed && weapon != null && !SmokePatch.IsPack(weapon))
            {
                Lips(__instance, weapon, layer);
                return;
            }

            if (_failed || weapon == null)
            {
                return;
            }

            try
            {
                var poser = __instance.ModelPlayerPoser;
                if (__instance._weaponPrefab == null && !MakeHands(__instance, weapon, layer, animateWeapon, out var whyNot))
                {
                    SmokerPlugin.Logger.LogInfo($"Smoker: Overall tab not dressed: {whyNot}");
                    return;
                }

                var prefab = __instance._weaponPrefab;
                var head = poser != null && poser.PBones != null && poser.PBones.Head != null ? poser.PBones.Head.Original : null;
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
                    SmokerPlugin.Logger.LogInfo($"Smoker: Overall tab not dressed: {why}");
                }
            }
            catch (Exception ex)
            {
                _failed = true;
                SmokerPlugin.Logger.LogWarning($"Smoker: the Overall tab's character can't smoke along (off until restart): {ex}");
            }
        }

        /// <summary>Weapon up with a cigarette in your lips (ArmedSmoke): the tab's character, holding that weapon, gets it in its lips too.</summary>
        private static void Lips(PlayerModelLoader loader, Item weapon, int layer)
        {
            try
            {
                var armed = ArmedSmoke.Current;
                var owner = armed != null ? armed.PreviewOwner : null;
                if (armed == null || armed.PreviewCigarette == null || owner == null || owner.HandsController == null ||
                    !Il2CppHelpers.Same(owner.HandsController.Item, weapon))
                {
                    return;
                }

                var poser = loader.ModelPlayerPoser;
                var head = poser != null && poser.PBones != null && poser.PBones.Head != null ? poser.PBones.Head.Original : null;
                PreviewLips.Begin(armed, head, poser != null ? poser.transform : null, layer);
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: the Overall tab's character couldn't take your armed cigarette: {ex.Message}");
            }
        }

        /// <summary>The pack's hands prefab on the menu body, set up as CreateWeapon sets up a weapon's (on the ribcage, Init, its
        /// animator to the poser's IK).</summary>
        private static bool MakeHands(PlayerModelLoader loader, Item item, int layer, bool animate, out string why)
        {
            why = null;
            var poser = loader.ModelPlayerPoser;
            var ribcage = poser != null && poser.PBones != null && poser.PBones.Ribcage != null ? poser.PBones.Ribcage.Original : null;
            if (ribcage == null)
            {
                why = "the menu body has no ribcage bone";
                return false;
            }

            if (item.UsePrefab == null || !Singleton<ObjectsFactory>.Instantiated)
            {
                why = "the pack has no hands prefab";
                return false;
            }

            var go = Singleton<ObjectsFactory>.Instance.CreateItemUsablePrefab(item, null);
            var prefab = go != null ? go.GetComponent<WeaponPrefab>() : null;
            if (prefab == null)
            {
                if (go != null)
                {
                    AssetPoolObject.ReturnToPool(go);
                }

                why = "the pack's hands prefab couldn't be made";
                return false;
            }

            var t = prefab.transform;
            t.SetParent(ribcage, false);
            t.localPosition = UMath.Vector3Zero;
            t.localRotation = UMath.QuaternionIdentity;
            go.SetActive(true);
            prefab.Init(null, true);
            var links = prefab.Hierarchy != null ? prefab.Hierarchy
                : prefab._objectInstance != null ? prefab._objectInstance.GetComponent<TransformLinks>() : null;
            var animator = links != null ? links.GetComponent<Animator>()
                : prefab._objectInstance != null ? prefab._objectInstance.GetComponent<Animator>() : null;
            loader._weaponPrefab = prefab;
            loader._weaponAnimator = animator != null ? UnityAnimatorWrapper.Create(animator) : null;
            if (loader._weaponAnimator != null)
            {
                loader._weaponAnimator.enabled = true;
            }

            poser.ChangeWeapon(prefab.AnimationEventsEmitter, loader._weaponAnimator, links, false, false, animate);
            TransformTools.SetLayersRecursively(poser.gameObject, layer);
            return true;
        }

        private static void BeforeClear(PlayerModelLoader __instance)
        {
            try
            {
                PreviewLips.Remove(__instance.ModelPlayerPoser != null ? __instance.ModelPlayerPoser.transform : null);
                HandsSetup.UndressPreview(__instance._weaponPrefab);
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: the Overall tab's character couldn't be undressed: {ex.Message}");
            }
        }
    }
}

namespace Smoker.Client
{
    /// <summary>Just before the menu body solves its hand IK: a smoking preview on it puts the markers where the hands go
    /// (PreviewSmoke.PlaceHands; the menu body has no meds states to place them itself).</summary>
    internal sealed class PreviewHandsPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(MenuPlayerPoser), nameof(MenuPlayerPoser.LateUpdate));

        private static bool _failed;

        [PatchPrefix]
        private static void Prefix(MenuPlayerPoser __instance)
        {
            if (_failed || PreviewSmoke.Active.Count == 0)
            {
                return;
            }

            try
            {
                var root = __instance.transform;
                foreach (var preview in PreviewSmoke.Active)
                {
                    if (preview != null && preview.On(root))
                    {
                        preview.PlaceHands();
                    }
                }
            }
            catch (System.Exception ex)
            {
                _failed = true;
                SmokerPlugin.Logger.LogWarning($"Smoker: the Overall tab's hands can't be placed (off until restart): {ex}");
            }
        }
    }
}
