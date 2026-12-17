using SPTushonka.Reflection.Patching;
using System.Collections.Generic;
using HarmonyLib;

namespace Smoker.Client
{
    /// <summary>The beef snack's own sounds (wrapper rustle, chewing) kept quiet on a hands prefab that is smoking: its sound
    /// player's animation-event handlers do nothing while it is listed here. SmokeAudio plays the smoke's sounds instead.</summary>
    internal static class SnackSounds
    {
        private static readonly HashSet<BaseSoundPlayer> Quiet = new HashSet<BaseSoundPlayer>();

        public static void Patch()
        {
            foreach (var handler in new[] { "SoundEventHandler", "SoundAtPointEventHandler", "EventReceiver" })
            {
                var method = AccessTools.Method(typeof(BaseSoundPlayer), handler, new[] { typeof(string) });
                if (method == null)
                {
                    SmokerPlugin.Logger.LogWarning($"Smoker: BaseSoundPlayer.{handler} not found, the snack's sounds may play while smoking");
                    continue;
                }

                new HandlerPatch(method).TryEnable();
            }
        }

        /// <summary>One of the sound player's animation-event handlers (SPT 5: ModulePatch, one instance per handler).</summary>
        private sealed class HandlerPatch : SmokerTargetPatch
        {
            internal HandlerPatch(System.Reflection.MethodBase target) : base(target)
            {
            }

            [PatchPrefix]
            private static bool Prefix(BaseSoundPlayer __instance) => !Quiet.Contains(__instance);
        }

        /// <summary>The prefab's sound player quiet or not. Players destroyed with their raid's prefabs are dropped as we go.</summary>
        public static void Set(WeaponPrefab prefab, bool quiet)
        {
            Quiet.RemoveWhere(s => s == null);
            var sound = prefab != null ? prefab.GetComponent<BaseSoundPlayer>() : null;
            if (sound == null)
            {
                return;
            }

            if (quiet)
            {
                Quiet.Add(sound);
            }
            else
            {
                Quiet.Remove(sound);
            }
        }
    }
}
