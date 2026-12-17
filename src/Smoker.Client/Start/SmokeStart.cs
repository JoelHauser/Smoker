using System;
using System.Collections.Generic;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.InventoryLogic;
using EFT.UI;
using EFT.UI.Screens;
using UnityEngine;
using BepInEx.Configuration;

namespace Smoker.Client
{
    internal enum SmokingMode { WeaponReady, WeaponLowered }

    /// <summary>The one way a smoke starts. The pack's Use, a quick slot and both shortcuts all end in Player.Proceed(FoodDrink), where
    /// LighterRule asks Refusal() and then plans the mode: the shortcuts only choose a pack, ask the same question first (so
    /// a refusal never touches the hands) and then use that pack as the inventory's Use does. Nothing is taken from a pack
    /// before the game itself applies it (SmokePatch).</summary>
    internal static class SmokeStart
    {
        private const float Again = 1.5f;               // a start takes this long to show in the hands: no second one meanwhile
        private static SmokingMode? _asked;             // set only while a shortcut's own call runs
        private static string _lastPack;
        private static float _startedAt = -10f;

        public static SmokingMode Mode =>
            _asked ?? (SmokerPlugin.DefaultMode != null ? SmokerPlugin.DefaultMode.Value : SmokingMode.WeaponReady);

        /// <summary>A pack whose cigarette was really begun (SmokePatch).</summary>
        public static void Remember(Item pack) => _lastPack = pack?.Id;

        /// <summary>Why your player can't smoke this pack now; null when they can. (An armed cigarette in the lips is asked about first,
        /// by LighterRule: using a pack then throws that one away.)</summary>
        public static string Refusal(Player player, FoodDrink pack)
        {
            if (player.HealthController == null || !player.HealthController.IsAlive)
            {
                return "You can't smoke now.";
            }

            var live = SmokeEvents.Live;
            if (live != null && Il2CppHelpers.Same(live.Owner, player))
            {
                return "Already smoking.";
            }

            if (pack.FoodDrinkComponent == null || pack.FoodDrinkComponent.HpPercent <= 0f)
            {
                return "This pack is empty.";
            }

            if (LighterRule.NeedsLighter(pack) && !LighterRule.HasLighter(player))
            {
                return "You need a lighter to smoke.";
            }

            return MouthAccess.Blocked(player);
        }

        // --- the shortcuts ----------------------------------------------------------------------------------------
        /// <summary>Every frame of a raid.</summary>
        public static void Keys(Player player)
        {
            var ready = SmokerPlugin.ReadyKey.Value;
            var lowered = SmokerPlugin.LoweredKey.Value;
            var toggle = SmokerPlugin.ToggleModeKey != null ? SmokerPlugin.ToggleModeKey.Value : KeyboardShortcut.Empty;
            var r = KeyPress.Down(ready);
            var l = KeyPress.Down(lowered);
            // the mode toggle; on a key it shares with a smoke shortcut, the one with more modifiers (as between the two shortcuts)
            var t = KeyPress.Down(toggle) && !(r && ready.Modifiers.Count() >= toggle.Modifiers.Count()) &&
                    !(l && lowered.Modifiers.Count() >= toggle.Modifiers.Count());
            if (t)
            {
                if (Playing(player))
                {
                    ToggleMode(player);
                }

                return;
            }

            if (!r && !l)
            {
                return;
            }

            // both on one key: the one with more modifiers (Ctrl+K over K)
            var mode = r && (!l || ready.Modifiers.Count() >= lowered.Modifiers.Count()) ? SmokingMode.WeaponReady : SmokingMode.WeaponLowered;
            if (!Playing(player))
            {
                return;                                 // typing, a menu, the inventory: not for us, and nothing to say
            }

            Start(player, mode);
        }

        /// <summary>The player is in control of the body: no screen, console, dialog or other window (they all show the cursor).</summary>
        private static bool Playing(Player player)
        {
            if (Cursor.visible || player.IsInventoryOpened || GamePlayerOwner.IgnoreInputInNPCDialog || GamePlayerOwner.IgnoreInputWithKeepResetLook)
            {
                return false;
            }

            var screen = EftScreenManager.Instance.CurrentBaseScreenController;
            if (screen == null || screen.ScreenType != EEftScreenType.BattleUI)
            {
                return false;
            }

            return !MonoBehaviourSingleton<PreloaderUI>.Instantiated || MonoBehaviourSingleton<PreloaderUI>.Instance.Console == null ||
                   !MonoBehaviourSingleton<PreloaderUI>.Instance.Console.IsConsoleVisible;
        }

        private static void Start(Player player, SmokingMode mode)
        {
            if (Time.time - _startedAt < Again)
            {
                return;
            }

            var armed = ArmedSmoke.Current;
            if (armed != null && !armed.CanMakeWay)
            {
                Say("Already smoking.");
                return;
            }

            var pack = Choose(player, out var why);
            if (pack == null)
            {
                Say(why);
                return;
            }

            why = Refusal(player, pack) ?? Busy(player);
            if (why == null && !player.HealthController.CanApplyItem(pack, EBodyPart.Common))
            {
                why = "You can't smoke now.";
            }

            if (why != null)
            {
                Say(why);
                return;
            }

            if (mode == SmokingMode.WeaponReady && !ArmedSmoke.SupportedWeapon(player, out var weapon))
            {
                Say(weapon == ArmedSmoke.NoFirearm ? "No gun in your hands: smoking with both hands." : "You can't keep the weapon up like this: smoking with both hands.", false);
            }

            _startedAt = Time.time;
            SmokerPlugin.Logger.LogInfo($"Smoker: shortcut, {mode}: pack {pack.Id} ({pack.FoodDrinkComponent.HpPercent:0.0} left)");
            _asked = mode;
            try
            {
                // the inventory's own "Use" of one cigarette (OneCigarettePatch)
                player.HealthController.ApplyItem(pack, EBodyPart.Common, 1f / UMath.Max(1f, pack.FoodDrinkComponent.MaxResource));
            }
            finally
            {
                _asked = null;
            }
        }

        /// <summary>What the hands or the body are in the middle of (the game would queue the pack behind it, or drop it unsaid).</summary>
        internal static string Busy(Player player)
        {
            var hands = player.HandsController;
            var mc = player.MovementContext;
            if (hands == null || mc == null || player.InventoryController.IsChangingWeapon || hands?.TryCast<Player.MedsController>() != null ||
                hands?.TryCast<Player.BaseGrenadeHandsController>() != null || hands?.TryCast<Player.FirearmController>() is Player.FirearmController gun && (gun.IsInReloadOperation() || gun.IsTriggerPressed) ||
                mc.IsStationaryWeaponInHands || mc.IsInMountedState || player.IsInBufferZone && !player.CanManipulateWithHandsInBufferZone)
            {
                return "Your hands are busy.";
            }

            return null;
        }

        private static readonly List<FoodDrink> Found = new List<FoodDrink>();
        private static readonly List<PackChoice.Candidate> Candidates = new List<PackChoice.Candidate>();

        /// <summary>Only packs on your own body: pockets, rig or backpack (Joel, 2026-12-03), bags inside them included; examined, and not
        /// being moved right now. The inventory's Use works from all three; the secure container is left out.</summary>
        private static FoodDrink Choose(Player player, out string why)
        {
            Found.Clear();
            Candidates.Clear();
            var inventory = player.InventoryController;
            var elsewhere = false;
            foreach (var item in inventory.Inventory.GetPlayerItems(EPlayerItems.Equipment).ToList())
            {
                if (!SmokePatch.IsPack(item) || !(item?.TryCast<FoodDrink>() is FoodDrink pack) || pack.FoodDrinkComponent == null || pack.FoodDrinkComponent.HpPercent <= 0f)
                {
                    continue;
                }

                var place = Place(inventory, pack);
                if (place < 0 || !inventory.Examined(item) || !item.CheckAction(null).Succeeded)
                {
                    elsewhere = true;
                    continue;
                }

                Found.Add(pack);
                Candidates.Add(new PackChoice.Candidate
                {
                    Id = pack.Id, Template = pack.TemplateId.ToString(), Left = pack.FoodDrinkComponent.HpPercent,
                    Place = place,
                });
            }

            var i = PackChoice.Pick(Candidates, _lastPack);
            var picked = i >= 0 ? Found[i] : null;
            Found.Clear();
            why = picked != null ? null : elsewhere ? "Put a cigarette pack in your pockets, rig or backpack." : "You have no cigarettes.";
            return picked;
        }

        private static readonly EquipmentSlot[] Places = { EquipmentSlot.Pockets, EquipmentSlot.TacticalVest, EquipmentSlot.Backpack };

        private static int Place(InventoryController inventory, Item pack)
        {
            for (var i = 0; i < Places.Length; i++)
            {
                var root = inventory.Inventory.Equipment.GetSlot(Places[i]).ContainedItem;
                if (root != null && root.GetAllItems().Contains(pack))
                {
                    return i;
                }
            }

            return -1;
        }

        // --- the mode ----------------------------------------------------------------------------------------------
        private static float _toggledAt = -10f;
        private static string _switch;          // what the toggle did to the cigarette lit now (SmokeSwitch.Try), for ModeChanged's note

        /// <summary>The toggle key: the setting flipped (F12 "Default smoking mode", saved with the config as any setting is), and a
        /// cigarette lit now changes over too (Joel 2026-12-06: SmokeSwitch). No smoke is started. ModeChanged says it.</summary>
        private static void ToggleMode(Player player)
        {
            if (Time.unscaledTime - _toggledAt < 0.25f || SmokerPlugin.DefaultMode == null)
            {
                return;                         // (a key bouncing or mashed: one switch per quarter second)
            }

            _toggledAt = Time.unscaledTime;
            var to = SmokerPlugin.DefaultMode.Value == SmokingMode.WeaponReady ? SmokingMode.WeaponLowered : SmokingMode.WeaponReady;
            try
            {
                _switch = SmokeSwitch.Try(player, to);
            }
            catch (Exception ex)
            {
                _switch = "something went wrong";
                SmokerPlugin.Logger.LogWarning($"Smoker: changing over the cigarette in hand failed: {ex}");
            }

            if (_switch != null)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: toggle to {to} with a cigarette lit: {(_switch.Length == 0 ? "it changes over" : "it stays: " + _switch)}");
            }

            SmokerPlugin.DefaultMode.Value = to;
            _switch = null;
        }

        /// <summary>A pack on your body for an armed cigarette to be smoked on with the weapon down (SmokeSwitch): the shortcuts' choice and
        /// checks, but no lighter needed and no "already smoking" (it is that cigarette).</summary>
        internal static FoodDrink PackForResume(Player player, out string why)
        {
            why = Busy(player);
            if (why != null)
            {
                return null;
            }

            var pack = Choose(player, out why);
            if (pack == null)
            {
                why = "you need a cigarette pack on you to smoke with the weapon down";
                return null;
            }

            if (!player.HealthController.CanApplyItem(pack, EBodyPart.Common))
            {
                why = "you can't use the pack now";
                return null;
            }

            return pack;
        }

        /// <summary>The inventory's own Use of the pack, smoked with the weapon down (SmokeSwitch's resume). Null when asked.</summary>
        internal static string UseLowered(Player player, FoodDrink pack)
        {
            _startedAt = Time.time;
            _asked = SmokingMode.WeaponLowered;
            try
            {
                player.HealthController.ApplyItem(pack, EBodyPart.Common, 1f / UMath.Max(1f, pack.FoodDrinkComponent.MaxResource));
                return null;
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: weapon down: the pack couldn't be used: {ex.Message}");
                return "the pack couldn't be used";
            }
            finally
            {
                _asked = null;
            }
        }

        private static SmokingMode? _said;

        /// <summary>The setting changed (the toggle key or the F12 menu): in a raid, the game's own notification says the mode, once per real
        /// change. From the F12 menu a cigarette already lit keeps its mode: then it says the change is for the next one. The toggle key changes
        /// it over too (SmokeSwitch) and says whether it could.</summary>
        public static void ModeChanged()
        {
            var mode = SmokerPlugin.DefaultMode.Value;
            if (_said == mode || !Singleton<GameWorld>.Instantiated)
            {
                _said = mode;
                return;
            }

            _said = mode;
            var text = mode == SmokingMode.WeaponReady ? "Smoking with weapon UP" : "Smoking with weapon DOWN";
            if (_switch != null)
            {
                // (the toggle key with a cigarette lit: SmokeSwitch said whether it changes over)
                Say(_switch.Length == 0 ? text : $"{text} from the next cigarette ({_switch})", false);
                SmokerPlugin.Logger.LogInfo($"Smoker: smoking mode {mode}{(_switch.Length == 0 ? " (this cigarette too)" : $" (for the next cigarette: {_switch})")}");
                return;
            }

            var world = Singleton<GameWorld>.Instance;
            var me = world != null ? world.MainPlayer : null;
            var lit = ArmedSmoke.Current != null || SmokeEvents.Live != null && me != null && Il2CppHelpers.Same(SmokeEvents.Live.Owner, me);
            Say(lit ? text + " from the next cigarette" : text, false);
            SmokerPlugin.Logger.LogInfo($"Smoker: smoking mode {mode}{(lit ? " (for the next cigarette: this one keeps its own)" : "")}");
        }

        public static void Say(string text, bool alert = true)
        {
            if (SmokerPlugin.Notifications.Value)
            {
                NotificationManager.DisplayMessageNotification(text, ENotificationDurationType.Default, alert ? ENotificationIconType.Alert : ENotificationIconType.Default);
            }
        }

        /// <summary>The raid is over.</summary>
        public static void Reset()
        {
            _asked = null;
            _switch = null;
            SmokeSwitch.Reset();
            _startedAt = -10f;
            MouthAccess.Forget();
        }
    }

    /// <summary>A shortcut pressed this frame. Not KeyboardShortcut.IsDown: that one fails while another key is held, and the player
    /// is usually walking.</summary>
    internal static class KeyPress
    {
        public static bool Down(KeyboardShortcut s)
        {
            if (s.MainKey == KeyCode.None || !Input.GetKeyDown(s.MainKey))
            {
                return false;
            }

            foreach (var m in s.Modifiers)
            {
                if (!Input.GetKey(m))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
