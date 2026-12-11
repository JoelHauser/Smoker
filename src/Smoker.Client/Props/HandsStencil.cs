using SPTushonka.Reflection.Il2Cpp;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Winter snow (SnowWetRenderer) is a screen pass over the G-buffer that skips pixels stencilled as hands. The
    /// game's p0 shaders write their material's _StencilType (AmbientHighlight.StencilType: 0 static, 1 characters, 2 hands):
    /// the hands and a weapon's LOD0 carry 2, loose items such as the matchbox, the lighters and the packs carry 1, so held
    /// in our hands they were snowed on outdoors. Our clones are marked 2; an item prefab's shared material gets a marked
    /// copy (the item in the world keeps its own). Standard has no stencil property: the ash and the coal take the game's
    /// shader too, with TipGlow drawing their glow.</summary>
    internal static class HandsStencil
    {
        private const int Hands = 2;
        private static readonly int StencilId = Shader.PropertyToID("_StencilType");
        private static readonly Dictionary<Material, Material> Copies = new Dictionary<Material, Material>();

        /// <summary>Marks a material Smoker made itself.</summary>
        public static Material Mark(Material m)
        {
            if (m != null && m.HasProperty(StencilId))
            {
                m.SetInt(StencilId, Hands);
            }

            return m;
        }

        /// <summary>A hands-stencilled copy of a game material (the same one while the source lives), or the source itself when
        /// its shader has no stencil property.</summary>
        public static Material For(Material shared)
        {
            if (shared == null || !shared.HasProperty(StencilId) || shared.GetInt(StencilId) == Hands)
            {
                return shared;
            }

            if (Copies.TryGetValue(shared, out var copy) && copy != null)
            {
                return copy;
            }

            Sweep();
            copy = Mark((new Material(shared) { name = shared.name + "_hands" }).KeepLoaded());
            Object.DontDestroyOnLoad(copy);
            Copies[shared] = copy;
            return copy;
        }

        public static Material[] For(Material[] shared) => shared?.Select(For).ToArray();

        /// <summary>Drops copies whose source went with a raid's bundles.</summary>
        private static void Sweep()
        {
            foreach (var dead in Copies.Where(kv => kv.Key == null || kv.Value == null).ToList())
            {
                if (dead.Value != null)
                {
                    Object.Destroy(dead.Value);
                }

                Copies.Remove(dead.Key);
            }
        }
    }
}
