using SPTushonka.Reflection.Patching;
using System.Reflection;
using EFT.UI.DragAndDrop;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>A pack's own colour behind it in the inventory. The game knows a few colour names only (TaxonomyColor); a variant's
    /// #RRGGBB is laid over the one it gave, with the game's own transparency. Only the variant's own item.</summary>
    // SPT 5: ItemView.UpdateStaticInfo is inlined into GridItemView.UpdateStaticInfo on 1.3.5 (its only caller): patched there
    internal sealed class ItemBackground : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(GridItemView), nameof(GridItemView.UpdateStaticInfo));

        [PatchPostfix]
        private static void Postfix(GridItemView __instance)
        {
            var item = __instance.Item;
            var hex = item == null ? null : Backend.VariantOf(item.StringTemplateId)?.BackgroundColor;
            if (hex == null || !TryParse(hex, out var r, out var g, out var b))
            {
                return;
            }

            var colour = new Color { r = r / 255f, g = g / 255f, b = b / 255f, a = __instance.OriginalBackgroundColor.a };
            __instance.BackgroundColor = colour;
            __instance.OriginalBackgroundColor = colour;
            __instance.Animator.Init(colour);
            __instance.UpdateColor();
        }

        /// <summary>#RRGGBB (pure, for tests).</summary>
        internal static bool TryParse(string hex, out byte r, out byte g, out byte b)
        {
            r = g = b = 0;
            return hex != null && hex.Length == 7 && hex[0] == '#' &&
                   byte.TryParse(hex.Substring(1, 2), System.Globalization.NumberStyles.AllowHexSpecifier, null, out r) &&
                   byte.TryParse(hex.Substring(3, 2), System.Globalization.NumberStyles.AllowHexSpecifier, null, out g) &&
                   byte.TryParse(hex.Substring(5, 2), System.Globalization.NumberStyles.AllowHexSpecifier, null, out b);
        }
    }
}
