using EFT.UI.DragAndDrop;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>A pack's own colour behind it in the inventory. The game knows a few colour names only (TaxonomyColor); a variant's
    /// #RRGGBB is laid over the one it gave, with the game's own transparency. Only the variant's own item.</summary>
    [HarmonyPatch(typeof(ItemView), nameof(ItemView.UpdateStaticInfo))]
    internal static class ItemBackground
    {
        [HarmonyPostfix]
        private static void Postfix(ItemView __instance, ref Color ___BackgroundColor, ref Color ___OriginalBackgroundColor)
        {
            var item = __instance.Item;
            var hex = item == null ? null : Backend.VariantOf(item.StringTemplateId)?.BackgroundColor;
            if (hex == null || !TryParse(hex, out var r, out var g, out var b))
            {
                return;
            }

            ___BackgroundColor = new Color(r / 255f, g / 255f, b / 255f, ___OriginalBackgroundColor.a);
            ___OriginalBackgroundColor = ___BackgroundColor;
            __instance.Animator.Init(___OriginalBackgroundColor);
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
