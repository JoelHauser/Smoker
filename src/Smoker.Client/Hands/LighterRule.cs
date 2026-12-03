using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using HarmonyLib;

namespace Smoker.Client
{
    /// <summary>What happens when your player uses a pack, before the game takes the hands: no lighter (when the pack
    /// needs one), the mouth covered, already smoking (SmokeStart.Refusal) and nothing happens; with an armed cigarette still in the lips, that one is thrown away first; otherwise
    /// the smoke goes ahead (and armed smoking is planned while the hands still hold the weapon).
    ///
    /// The check sits on Player.Proceed(FoodDrink, ...), in Player and in every subclass that overrides it (Fika's
    /// players do). Subclasses in assemblies that load after this plugin are patched as their assembly loads.</summary>
    internal static class LighterRule
    {
        private static readonly Type[] ProceedArgs = { typeof(FoodDrink), typeof(float), typeof(Callback<IMedsController>), typeof(int), typeof(bool) };
        private static readonly HashSet<MethodBase> Patched = new HashSet<MethodBase>();
        private static Harmony _harmony;

        public static void Patch(Harmony harmony)
        {
            _harmony = harmony;
            AppDomain.CurrentDomain.AssemblyLoad += (_, e) => PatchAssembly(e.LoadedAssembly, true);
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                PatchAssembly(assembly, false);
            }

            SmokerPlugin.Log.LogInfo($"Smoker: lighter rule on {string.Join(", ", Patched.Select(m => m.DeclaringType?.Name))}");
        }

        private static void PatchAssembly(Assembly assembly, bool late)
        {
            try
            {
                foreach (var type in Types(assembly).Where(t => typeof(Player).IsAssignableFrom(t)))
                {
                    var method = type.GetMethod("Proceed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly, null, ProceedArgs, null);
                    if (method == null || method.IsAbstract || !Patched.Add(method))
                    {
                        continue;
                    }

                    _harmony.Patch(method, prefix: new HarmonyMethod(typeof(LighterRule), nameof(Prefix)));
                    if (late)
                    {
                        SmokerPlugin.Log.LogInfo($"Smoker: lighter rule on {type.Name} ({assembly.GetName().Name}, loaded later)");
                    }
                }
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: could not check {assembly.GetName().Name} for players: {ex.Message}");
            }
        }

        private static IEnumerable<Type> Types(Assembly assembly)
        {
            if (assembly.IsDynamic)
            {
                return Array.Empty<Type>();
            }

            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                return ex.Types.Where(t => t != null);
            }
            catch
            {
                return Array.Empty<Type>();
            }
        }

        private static bool Prefix(Player __instance, FoodDrink foodDrink, Callback<IMedsController> callback)
        {
            if (__instance == null || !__instance.IsYourPlayer || !SmokePatch.IsPack(foodDrink))
            {
                return true;
            }

            var why = SmokeStart.Refusal(__instance, foodDrink);
            var armed = ArmedSmoke.Current;
            if (armed != null && armed.Owns(__instance) && !(why == null && armed.MakeWay()))
            {
                // one cigarette at a time: using a pack with one in the lips throws that one away (the left hand tosses it
                // when it can leave the weapon)
                Refuse(callback, "Already smoking",
                    armed.CancelByPlayer() ? "Throwing away the cigarette in your mouth." : "Finish the cigarette in your mouth first.", false);
                return false;
            }

            if (why != null)
            {
                Refuse(callback, "Can't smoke", why, true);
                return false;
            }

            ArmedSmoke.Plan(__instance, foodDrink);
            return true;
        }

        internal static bool NeedsLighter(FoodDrink pack) =>
            Backend.VariantOf(pack.TemplateId.ToString())?.RequireLighter ?? Backend.Config.Packs.RequireLighter;

        /// <summary>Carrying something to light it with: the first of the config's lighter ids the player has on them that
        /// can light (matches only with "Experimental: matches" on).</summary>
        public static bool HasLighter(Player player)
        {
            var ids = Backend.Config.Packs.LighterIds;
            return player.Inventory.GetPlayerItems(EPlayerItems.Equipment).Any(i => ids.Contains(i.TemplateId.ToString()) && Ignition.Counts(i.TemplateId.ToString()));
        }

        private static void Refuse(Callback<IMedsController> callback, string reason, string message, bool alert)
        {
            NotificationManager.DisplayMessageNotification(message, ENotificationDurationType.Default,
                alert ? ENotificationIconType.Alert : ENotificationIconType.Default);
            callback?.Invoke(new Result<IMedsController>(null, reason));
        }
    }
}
