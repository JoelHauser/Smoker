using System;
using System.Collections.Generic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Which of a hands Animator's layers is the "Hands" one (the item states: OUT TO USE, USE, USE 1, ABORT n).
    /// On EFT 0.16.9 it was layer 1; on 1.3.5 the snack's first-person controller has that one layer only, as layer 0
    /// (2026-12-09: every read of layer 1 came back empty, so nothing of ours ever played). Found by name, once per animator.</summary>
    internal static class HandsLayers
    {
        private const string Name = "Hands";
        private static readonly Dictionary<IntPtr, int> Cache = new Dictionary<IntPtr, int>();
        private static readonly HashSet<string> Logged = new HashSet<string>();

        public static int Of(Animator animator)
        {
            if (animator == null)
            {
                return 0;
            }

            var key = animator.Pointer;
            if (Cache.TryGetValue(key, out var layer))
            {
                return layer;
            }

            var count = 0;
            layer = -1;
            try
            {
                count = animator.layerCount;
                for (var i = 0; i < count && layer < 0; i++)
                {
                    if (animator.GetLayerName(i) == Name)
                    {
                        layer = i;
                    }
                }
            }
            catch (Exception)
            {
                // (an animator not ready yet: decided by count below)
            }

            if (count == 0)
            {
                return 0;                       // not initialized: ask again next time
            }

            if (layer < 0)
            {
                layer = count > 1 ? 1 : 0;
            }

            Cache[key] = layer;
            var controller = animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : "none";
            if (Logged.Add($"{controller}:{layer}:{count}"))
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: {controller}'s hands states are on layer {layer} of {count}");
            }

            return layer;
        }

        /// <summary>The animator's controller changed (or it went back to the pool): look again next time.</summary>
        public static void Forget(Animator animator)
        {
            if (animator != null)
            {
                Cache.Remove(animator.Pointer);
            }
        }
    }
}
