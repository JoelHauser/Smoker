using SPTushonka.Reflection.Patching;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.NetworkPackets;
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
        private static readonly Type[] MedsArgs = { typeof(Meds), typeof(OneAndList<EBodyPart>), typeof(Callback<IMedsController>), typeof(int), typeof(bool) };
        private static readonly HashSet<MethodBase> Patched = new HashSet<MethodBase>();
        public static void Patch()
        {
            AppDomain.CurrentDomain.AssemblyLoad += (_, e) => PatchAssembly(e.LoadedAssembly, true);
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                PatchAssembly(assembly, false);
            }

            SmokerPlugin.Logger.LogInfo($"Smoker: lighter rule on {string.Join(", ", Patched.Select(m => m.DeclaringType?.Name))}");
        }

        private static void PatchAssembly(Assembly assembly, bool late)
        {
            try
            {
                foreach (var type in Types(assembly).Where(t => typeof(Player).IsAssignableFrom(t)))
                {
                    var meds = type.GetMethod("Proceed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly, null, MedsArgs, null);
                    if (meds != null && !meds.IsAbstract && Patched.Add(meds))
                    {
                        new MedsProceedPatch(meds).Enable();
                    }

                    var method = type.GetMethod("Proceed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly, null, ProceedArgs, null);
                    if (method == null || method.IsAbstract || !Patched.Add(method))
                    {
                        continue;
                    }

                    new FoodProceedPatch(method).Enable();
                    if (late)
                    {
                        SmokerPlugin.Logger.LogInfo($"Smoker: lighter rule on {type.Name} ({assembly.GetName().Name}, loaded later)");
                    }
                }
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: could not check {assembly.GetName().Name} for players: {ex.Message}");
            }
        }

        /// <summary>Player.Proceed(FoodDrink, ...) in one player class (SPT 5: ModulePatch, one instance per class).</summary>
        private sealed class FoodProceedPatch : SmokerTargetPatch
        {
            internal FoodProceedPatch(MethodBase target) : base(target)
            {
            }

            [PatchPrefix]
            private static bool Prefix(Player __instance, FoodDrink foodDrink, Callback<IMedsController> callback) =>
                LighterRule.Prefix(__instance, foodDrink, callback);
        }

        /// <summary>Player.Proceed(Meds, ...) in one player class.</summary>
        private sealed class MedsProceedPatch : SmokerTargetPatch
        {
            internal MedsProceedPatch(MethodBase target) : base(target)
            {
            }

            [PatchPrefix]
            private static bool Prefix(Player __instance, Meds __0, Callback<IMedsController> callback) => MedsPrefix(__instance, __0, callback);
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
            if (__instance == null || !__instance.IsYourPlayer)
            {
                return true;
            }

            if (!SmokePatch.IsPack(foodDrink))
            {
                if (WhileSmokingInHands(__instance, foodDrink, false, callback))
                {
                    return false;
                }

                MakeWayToEat(__instance, foodDrink);
                return true;
            }

            if (SmokeSwitch.IsResume(foodDrink))
            {
                // the armed cigarette going on with the weapon down (SmokeSwitch): it is that cigarette, not a new one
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

        /// <summary>Meds used with an armed cigarette in the lips (Joel 2026-12-06: "they should be able to use the item"): allowed; the
        /// cigarette stays in the lips while the hands do it (ArmedSmoke has no hand free then and waits). A burnt-out butt just falls.</summary>
        private static bool MedsPrefix(Player __instance, Meds __0, Callback<IMedsController> callback)
        {
            if (WhileSmokingInHands(__instance, __0, true, callback))
            {
                return false;
            }

            var armed = __instance != null && __instance.IsYourPlayer ? ArmedSmoke.Current : null;
            if (armed != null && armed.Owns(__instance) && armed.HasCigarette)
            {
                armed.MakeWay();
            }

            return true;
        }

        /// <summary>Something used while the pack is smoked in the hands (no weapon up): the game would refuse it (a meds use won't give up
        /// the hands). Food/drink: the cigarette is put out and the item used after; meds: it goes to the lips first (SwitchToArmed) and
        /// the meds follow (PendingUse). True when it is handled so (this use is held back for now).</summary>
        internal static bool WhileSmokingInHands(Player player, Item item, bool meds, Callback<IMedsController> callback)
        {
            if (player == null || !player.IsYourPlayer || item == null || !SmokingFreedom.Smoking(player))
            {
                return false;
            }

            var armed = ArmedSmoke.Current;
            if (armed != null && armed.Owns(player) && armed.HasCigarette)
            {
                return false;           // (the lips have it already, the hands only lowering: the armed rules apply)
            }

            var live = SmokeEvents.Live;
            if (live == null || !Il2CppHelpers.Same(live.Owner, player) || live.Controller == null || live.HandedOff)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: {item.ShortName.Localized()} used with the pack in the hands, but no smoke of ours to make way " +
                                         $"({(live == null ? "none live" : live.HandedOff ? "handed off" : live.Controller == null ? "no controller" : "another player's")}): the game decides");
                return false;
            }

            var name = item.ShortName.Localized();
            string lipsWhy = null;
            if (meds && live.SmokingNow)
            {
                lipsWhy = live.SwitchToArmed();
                if (lipsWhy == null)
                {
                    PendingUse.Begin(player, item, true);
                    SmokerPlugin.Logger.LogInfo($"Smoker: {name} used while smoking: the cigarette to the lips first");
                    callback?.Invoke(new Result<IMedsController>(null, "smoking: to the lips first"));
                    return true;
                }
            }

            PendingUse.Begin(player, item, false);
            SmokerPlugin.Logger.LogInfo($"Smoker: {name} used while smoking: the cigarette put out first{(lipsWhy != null ? $" (not to the lips: {lipsWhy})" : "")}");
            live.Controller.Remove();         // (PutOutPatch: tossed, as a click does)
            callback?.Invoke(new Result<IMedsController>(null, "smoking: put out first"));
            return true;
        }

        /// <summary>Food or drink (not a pack) with an armed cigarette in the mouth: the cigarette falls and the food goes ahead
        /// (Joel 2026-12-06). The inventory, quick slots, or a mod using loose loot off the ground: all end in Player.Proceed.</summary>
        private static void MakeWayToEat(Player player, FoodDrink food)
        {
            if (player == null || !player.IsYourPlayer)
            {
                return;
            }

            var armed = ArmedSmoke.Current;
            if (armed == null || !armed.Owns(player) || !armed.HasCigarette || armed.MakeWay())
            {
                return;
            }

            armed.DropToEat(food.ShortName.Localized());
            SmokeStart.Say("You spit out your cigarette.", false);
        }

        /// <summary>The note (pure, for tests).</summary>
        internal static string MouthBusyText(bool tossing, string key) =>
            tossing ? "Wait until the cigarette is thrown away."
            : key != null ? $"Toss your cigarette first ({key})."
            : "Toss your cigarette first (use the pack again).";

        internal static bool NeedsLighter(FoodDrink pack) =>
            Backend.VariantOf(pack.TemplateId.ToString())?.RequireLighter ?? Backend.Config.Packs.RequireLighter;

        /// <summary>Carrying something to light it with: the first of the config's lighter ids the player has on them that
        /// can light.</summary>
        public static bool HasLighter(Player player)
        {
            var ids = Backend.Config.Packs.LighterIds;
            return player.Inventory.GetPlayerItems(EPlayerItems.Equipment).Any(i => ids.Contains(i.TemplateId.ToString()));
        }

        private static void Refuse(Callback<IMedsController> callback, string reason, string message, bool alert)
        {
            if (SmokerPlugin.Notifications.Value)
            {
                NotificationManager.DisplayMessageNotification(message, ENotificationDurationType.Default,
                    alert ? ENotificationIconType.Alert : ENotificationIconType.Default);
            }
            callback?.Invoke(new Result<IMedsController>(null, reason));
        }
    }
}
