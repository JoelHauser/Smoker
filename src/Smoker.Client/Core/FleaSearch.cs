using System;
using System.Linq;
using System.Reflection;
using EFT.HandBook;
using EFT.UI;
using HarmonyLib;

namespace Smoker.Client
{
    /// <summary>The flea market's (and the handbook's) search finds every smokable pack, custom ones too, when the text typed is "cigs" or
    /// "cigarette(s)", or on the way to one of them (from "cig"): Joel, 2026-12-05. The game shows an entry when its localized
    /// name contains the text (BrowseCategoriesPanel.Filter, 3 characters or more), so a custom pack named after its brand never
    /// came up for "cigs". The match runs in a compiler-made predicate (a nested class of BrowseCategoriesPanel holding the typed
    /// text in a string field "value"); its generated name changes between game versions, so it is found by its shape. Not found:
    /// one log line, the search stays the game's own.</summary>
    internal static class FleaSearch
    {
        private static readonly string[] Words = { "cigs", "cigarettes" };

        /// <summary>The typed text asks for cigarettes (pure, for tests): "cig" or more, and the start of "cigs" or "cigarettes".</summary>
        internal static bool AsksForCigarettes(string typed)
        {
            var t = typed?.Trim();
            return t != null && t.Length >= 3 && Words.Any(w => w.StartsWith(t, StringComparison.OrdinalIgnoreCase));
        }

        /// SPT 5 (EFT 1.3.5, IL2CPP): interop methods have no IL to look for string.IndexOf in. The predicate is found by the closure's
        /// shape instead: a nested class of BrowseCategoriesPanel holding the panel and the typed text (a SearchQuery "query" on 1.3.5,
        /// a string "value" on older builds), whose first bool(HandbookNode) lambda is the name match (4.1's method_1: Allowed,
        /// Localized, IndexOf; the later one is FilteredNodes.ContainsKey).
        [HarmonyPatch]
        private static class PredicatePatch
        {
            private static PropertyInfo _text, _panel;
            private static bool _warned;

            private static MethodBase TargetMethod()
            {
                foreach (var nested in typeof(BrowseCategoriesPanel).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                {
                    var props = nested.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    var text = props.FirstOrDefault(p => p.Name == "query" && p.PropertyType.Name == "SearchQuery")
                               ?? props.FirstOrDefault(p => p.Name == "value" && p.PropertyType == typeof(string));
                    var panel = props.FirstOrDefault(p => p.PropertyType == typeof(BrowseCategoriesPanel));
                    if (text == null || panel == null)
                    {
                        continue;
                    }

                    var match = nested.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                        .Where(m => m.ReturnType == typeof(bool) && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType == typeof(HandbookNode)
                                    && m.Name.Contains("_b__"))
                        .OrderBy(m => int.TryParse(m.Name.Substring(m.Name.LastIndexOf("_b__", StringComparison.Ordinal) + 4), out var n) ? n : int.MaxValue)
                        .FirstOrDefault();
                    if (match == null)
                    {
                        continue;
                    }

                    _text = text;
                    _panel = panel;
                    return match;
                }

                return null;
            }

            private static bool Prepare(MethodBase original)
            {
                if (original != null)
                {
                    return true;
                }

                if (TargetMethod() != null)
                {
                    return true;
                }

                SmokerPlugin.Logger.LogWarning("Smoker: the flea search's name match was not found: \"cigs\" finds only packs named so");
                return false;
            }

            /// <summary>The typed text: SearchQuery._text on 1.3.5, the string itself before.</summary>
            private static string Typed(object closure)
            {
                var v = _text.GetValue(closure);
                if (v is string s)
                {
                    return s;
                }

                return v?.GetType().GetProperty("_text", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(v) as string;
            }

            [HarmonyPostfix]
            private static void Postfix(object __instance, HandbookNode x, ref bool __result)
            {
                if (__result || x?.Data?.Item == null)
                {
                    return;
                }

                try
                {
                    if (!AsksForCigarettes(Typed(__instance)) || !Backend.PackIds.Contains(x.Data.Item.TemplateId.ToString()))
                    {
                        return;
                    }

                    var panel = (_panel.GetValue(__instance) as Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)?.TryCast<BrowseCategoriesPanel>();
                    __result = panel == null || panel.Allowed(x);
                }
                catch (Exception ex)
                {
                    // the game's own answer stands; said once (this runs for every handbook node of every search)
                    if (!_warned)
                    {
                        _warned = true;
                        SmokerPlugin.Logger.LogWarning($"Smoker: the flea search's \"cigs\" match failed, the game's own search stands: {ex.Message}");
                    }
                }
            }
        }    }
}
