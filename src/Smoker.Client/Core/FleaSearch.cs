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

        [HarmonyPatch]
        private static class PredicatePatch
        {
            private static FieldInfo _value, _panel;
            private static bool _warned;

            private static MethodBase TargetMethod()
            {
                foreach (var nested in typeof(BrowseCategoriesPanel).GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
                {
                    var value = nested.GetField("value", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    var panel = nested.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                        .FirstOrDefault(f => f.FieldType == typeof(BrowseCategoriesPanel));
                    if (value == null || value.FieldType != typeof(string) || panel == null)
                    {
                        continue;
                    }

                    foreach (var m in nested.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        var ps = m.GetParameters();
                        if (m.ReturnType != typeof(bool) || ps.Length != 1 || ps[0].ParameterType != typeof(HandbookNode) || !CallsIndexOf(m))
                        {
                            continue;
                        }

                        _value = value;
                        _panel = panel;
                        return m;
                    }
                }

                return null;
            }

            /// <summary>The method's IL calls string.IndexOf (call / callvirt tokens resolved; the class's other predicate doesn't).</summary>
            private static bool CallsIndexOf(MethodInfo m)
            {
                try
                {
                    var il = m.GetMethodBody()?.GetILAsByteArray();
                    if (il == null)
                    {
                        return false;
                    }

                    for (var i = 0; i + 4 < il.Length; i++)
                    {
                        if (il[i] != 0x28 && il[i] != 0x6F)           // call, callvirt
                        {
                            continue;
                        }

                        var token = BitConverter.ToInt32(il, i + 1);
                        try
                        {
                            var called = m.Module.ResolveMethod(token);
                            if (called != null && called.Name == nameof(string.IndexOf) && called.DeclaringType == typeof(string))
                            {
                                return true;
                            }
                        }
                        catch (Exception)
                        {
                            // not a method token at this byte
                        }
                    }
                }
                catch (Exception)
                {
                }

                return false;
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

                SmokerPlugin.Log.LogWarning("Smoker: the flea search's name match was not found: \"cigs\" finds only packs named so");
                return false;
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
                    if (!AsksForCigarettes(_value.GetValue(__instance) as string) || !Backend.PackIds.Contains(x.Data.Item.TemplateId.ToString()))
                    {
                        return;
                    }

                    var panel = _panel.GetValue(__instance) as BrowseCategoriesPanel;
                    __result = panel == null || panel.Allowed(x);
                }
                catch (Exception ex)
                {
                    // the game's own answer stands; said once (this runs for every handbook node of every search)
                    if (!_warned)
                    {
                        _warned = true;
                        SmokerPlugin.Log.LogWarning($"Smoker: the flea search's \"cigs\" match failed, the game's own search stands: {ex.Message}");
                    }
                }
            }
        }
    }
}
