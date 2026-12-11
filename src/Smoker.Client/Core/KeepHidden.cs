using System.Collections.Generic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Renderers Smoker hides by switching them off (the snack's jerky bag, the lighter bundle's own flame cones, the flame
    /// ribbon once out, a closed pack's cigarettes), kept off. Another mod may switch every renderer under the hands back on each
    /// frame: Total Optimization's PlayerWeaponSentinel does, in LateUpdate (2026-12-08 Forge report: the jerky bag at the mouth
    /// during the light-up). This runs just before each frame is drawn, after every LateUpdate, so ours is the last word. It doesn't
    /// depend on a smoke being under way: the bag showed before the smoke had started. Says so once a session, naming the mesh.</summary>
    internal static class KeepHidden
    {
        private static readonly HashSet<Renderer> Hidden = new HashSet<Renderer>();
        private static readonly List<Renderer> Gone = new List<Renderer>();
        private static bool _hooked;
        private static bool _said;

        /// <summary>Off, and kept off until Show.</summary>
        public static void Hide(Renderer renderer)
        {
            if (renderer == null)
            {
                return;
            }

            renderer.enabled = false;
            if (Hidden.Add(renderer) && !_hooked)
            {
                _hooked = true;
                Application.onBeforeRender += Frame;
            }
        }

        /// <summary>On, and no longer kept off.</summary>
        public static void Show(Renderer renderer)
        {
            if (renderer == null)
            {
                return;
            }

            Hidden.Remove(renderer);
            renderer.enabled = true;
        }

        public static void Set(Renderer renderer, bool visible)
        {
            if (visible)
            {
                Show(renderer);
            }
            else
            {
                Hide(renderer);
            }
        }

        /// <summary>Plugin teardown (hot reload): unhooked, nothing kept off any more.</summary>
        public static void Unhook()
        {
            if (_hooked)
            {
                _hooked = false;
                Application.onBeforeRender -= Frame;
            }

            Hidden.Clear();
        }

        private static void Frame()
        {
            foreach (var r in Hidden)
            {
                if (r == null)
                {
                    Gone.Add(r);        // destroyed (our props removed, the hands unloaded)
                    continue;
                }

                if (!r.enabled)
                {
                    continue;
                }

                r.enabled = false;
                if (!_said)
                {
                    _said = true;
                    SmokerPlugin.Logger.LogWarning($"Smoker: another mod switched a mesh Smoker hides ({r.name}) back on; hidden again " +
                                                "each frame (Total Optimization's weapon sentinel does this)");
                }
            }

            if (Gone.Count > 0)
            {
                foreach (var r in Gone)
                {
                    Hidden.Remove(r);
                }

                Gone.Clear();
            }

            if (Hidden.Count == 0)
            {
                _hooked = false;
                Application.onBeforeRender -= Frame;
            }
        }
    }
}
