using SPTushonka.Reflection.Patching;
using System.Reflection;
using EFT;
using HarmonyLib;

namespace Smoker.Client
{
    /// <summary>What a smoke in the hands (the game's meds use of the pack) no longer stops you doing (Joel 2026-12-06): opening doors,
    /// and any other interaction (taking an item off the ground, a switch); getting up from prone. The game blocks both for every meds
    /// use (MedsController.CanInteract is false; MovementContext.CanStandAt refuses prone + UsingMeds). Your own player, a pack only:
    /// real meds keep the game's rules.</summary>
    internal static class SmokingFreedom
    {
        /// <summary>The player is smoking a pack in the hands (not armed: then the weapon has the hands and none of this applies).</summary>
        internal static bool Smoking(Player player) =>
            player != null && player.IsYourPlayer && player.HandsController?.TryCast<Player.MedsController>() is Player.MedsController mc && mc.Item != null && SmokePatch.IsPack(mc.Item);

        /// <summary>SPT 5: MedsController.CanInteract and AbstractHandsController.SupportPickup are `return false` bodies the IL2CPP
        /// build folded together with ~930 others (bot AI checks, GraphManager.IsInVR...): a patch on either runs for all of them,
        /// with `this` of any type. So the patches only compare pointers: this is your player's meds controller while it smokes a
        /// pack in the hands, refreshed once a frame (RaidTracker.Update); zero otherwise. No field is read from an object that
        /// may not be a hands controller at all.</summary>
        internal static System.IntPtr SmokingHands;

        internal static void Refresh(Player player)
        {
            var hands = Smoking(player) ? player.HandsController : null;
            SmokingHands = hands != null ? hands.Pointer : System.IntPtr.Zero;
        }
    }

    internal sealed class SmokingInteractPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player.MedsController), nameof(Player.MedsController.CanInteract));

        [PatchPostfix]
        private static void Postfix(Player.MedsController __instance, ref bool __result)
        {
            // (a folded body: __instance may be any type; see SmokingHands)
            if (!__result && SmokingFreedom.SmokingHands != System.IntPtr.Zero && __instance != null && __instance.Pointer == SmokingFreedom.SmokingHands)
            {
                __result = true;
            }
        }
    }

    /// <summary>Doors, switches and "Take" while the pack is smoked in the hands (2026-12-16, SPT 5: refused on 1.3.5 although the
    /// raycast finds the door and CanInteract says yes). The interaction itself asks MovementContext.CanInteract (0.16.9: "Busy now,
    /// can't interact" while the hands are in an interaction or the hand progress is above 0), which 1.3.5's smoking hands trip. Only
    /// that "busy" answer is cleared, only for your player smoking a pack in the hands; the state and prone rules stay the game's.</summary>
    internal sealed class SmokingBusyPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredPropertyGetter(typeof(MovementContext), nameof(MovementContext.CanInteract));

        [PatchPostfix]
        private static void Postfix(MovementContext __instance, ref Diz.LanguageExtensions.Error __result)
        {
            if (__result == null || SmokingFreedom.SmokingHands == System.IntPtr.Zero || __instance == null)
            {
                return;
            }

            try
            {
                var player = __instance._player;
                if (player == null || player.HandsController == null || player.HandsController.Pointer != SmokingFreedom.SmokingHands)
                {
                    return;
                }

                // the game's own rules other than "busy" still apply
                if (player.CurrentState == null || !player.CurrentState.CanInteract || __instance.IsInPronePose && !__instance.CanSit)
                {
                    return;
                }

                __result = null;
            }
            catch (System.Exception ex)
            {
                SmokerPlugin.Logger.LogWarning("Smoker: the while-smoking interaction check failed, the game's answer kept: " + ex.Message);
            }
        }
    }

    internal sealed class SmokingStandPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(MovementContext), nameof(MovementContext.CanStandAt));

        [PatchPrefix]
        private static void Prefix(MovementContext __instance, out bool __state)
        {
            __state = false;
            if (__instance != null && __instance.IsInPronePose && (__instance._physicalCondition & EPhysicalCondition.UsingMeds) != 0 &&
                SmokingFreedom.Smoking(__instance._player))
            {
                __instance._physicalCondition &= ~EPhysicalCondition.UsingMeds;     // (for this one test: the rest of it still applies)
                __state = true;
            }
        }

        [PatchPostfix]
        private static void Postfix(MovementContext __instance, bool __state)
        {
            if (__state)
            {
                __instance._physicalCondition |= EPhysicalCondition.UsingMeds;
            }
        }
    }
}

namespace Smoker.Client
{
    /// <summary>An item used while the pack is smoked in the hands (Joel 2026-12-06: "not able to use items on the ground while smoking":
    /// the game won't take the hands from a meds use, so UseLooseLoot's "Use" and the inventory's did nothing). Food or drink: the
    /// cigarette is put out (as a click does: tossed) and the item used once the hands are free. Meds: the cigarette goes to the lips as
    /// at a weapon-up switch (SmokeEvents.SwitchToArmed) and the meds are used as soon as the lips have it (meds with an armed cigarette
    /// are allowed); no gun to bring up: put out as for food. Given up after a few seconds.</summary>
    internal sealed class PendingUse : UnityEngine.MonoBehaviour
    {
        public PendingUse(System.IntPtr pointer) : base(pointer) { }

        private const float GiveUp = 8f;

        private EFT.Player _player;
        private EFT.InventoryLogic.Item _item;
        private bool _toLips;
        private float _since;

        private static PendingUse _current;

        internal static bool Waiting => _current != null;

        internal static void Begin(EFT.Player player, EFT.InventoryLogic.Item item, bool toLips)
        {
            if (_current != null)
            {
                Destroy(_current.gameObject);
            }

            var go = new UnityEngine.GameObject("SmokerPendingUse");
            _current = go.AddComponent<PendingUse>();
            _current._player = player;
            _current._item = item;
            _current._toLips = toLips;
            _current._since = UnityEngine.Time.time;
        }

        internal static void Cancel()
        {
            if (_current != null)
            {
                Destroy(_current.gameObject);
                _current = null;
            }
        }

        private void Update()
        {
            if (_player == null || _item == null || _player.HealthController == null || !_player.HealthController.IsAlive ||
                UnityEngine.Time.time - _since > GiveUp)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: the {(_item != null ? _item.ShortName.Localized() : "item")} wasn't used after the smoke (gave up)");
                Cancel();
                return;
            }

            bool ready;
            if (_toLips)
            {
                var armed = ArmedSmoke.Current;
                ready = armed != null && armed.Owns(_player) && armed.HasCigarette;     // the lips have it: meds may come
            }
            else
            {
                ready = !SmokingFreedom.Smoking(_player);                              // the smoking hands are gone
            }

            if (!ready)
            {
                return;
            }

            // (the smoke's own use may still be ending: the game refuses any item while a meds effect runs; tried again until it takes)
            if (UnityEngine.Time.time < _nextTry)
            {
                return;
            }

            _nextTry = UnityEngine.Time.time + 0.2f;
            if (!_player.HealthController.ApplyItem(_item, EBodyPart.Common))
            {
                return;
            }

            SmokerPlugin.Logger.LogInfo($"Smoker: now using the {_item.ShortName.Localized()} (asked for while smoking)");
            Cancel();
        }

        private float _nextTry;

        private void OnDestroy()
        {
            if (Il2CppHelpers.Same(_current, this))
            {
                _current = null;
            }
        }
    }
}

namespace Smoker.Client
{
    /// <summary>A door opened while the pack is smoked in the hands (Joel 2026-12-06: "the door just opens without any left hand
    /// animation"). The door state's hand animation (MovementContext.SetInteractInHands) only plays on an idle weapon, so with the smoking
    /// hands nothing played and the weight that takes the left hand to the door's grip (Player.ThirdIkWeight, IkProcess) stayed 0. Here
    /// it is raised when the grip is set and let down after the push: the left hand (free once the light-up is over) reaches the handle.</summary>
    internal sealed class DoorReachPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(MovementContext), nameof(MovementContext.SetIKInteraction));

        private const float Hold = 0.55f;

        [PatchPostfix]
        private static void Postfix(MovementContext __instance, GripPose grip)
        {
            if (grip == null || !SmokingFreedom.Smoking(__instance._player))
            {
                return;
            }

            var live = SmokeEvents.Live;
            if (live == null || !Il2CppHelpers.Same(live.Owner, __instance._player) || !live.LeftHandFree)
            {
                return;
            }

            __instance._player.ThirdIkWeight.Target = 1f;
            DoorReach.LetDownAfter(__instance._player, Hold);
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo("Smoker: a door while smoking: the left hand reaches for it");
            }
        }
    }

    internal sealed class DoorReach : UnityEngine.MonoBehaviour
    {
        public DoorReach(System.IntPtr pointer) : base(pointer) { }

        private Player _player;
        private float _at;

        private static DoorReach _current;

        /// <summary>One timer: a second grip set before the first let down extends it (two timers let the first drop the weight
        /// while the second door's reach was still on).</summary>
        internal static void LetDownAfter(Player player, float seconds)
        {
            if (_current == null || !ReferenceEquals(_current._player, player))
            {
                if (_current != null)
                {
                    _current.LetDown();
                }

                _current = new UnityEngine.GameObject("SmokerDoorReach").AddComponent<DoorReach>();
                _current._player = player;
            }

            _current._at = UnityEngine.Time.time + seconds;
        }

        private void LetDown()
        {
            if (_player != null)
            {
                _player.ThirdIkWeight.Target = 0f;
            }

            Destroy(gameObject);
        }

        private void Update()
        {
            if (_player == null || UnityEngine.Time.time >= _at)
            {
                LetDown();
            }
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(_current, this))
            {
                _current = null;
            }
        }
    }
}

namespace Smoker.Client
{
    /// <summary>Picking things up while the pack is smoked in the hands (Joel 2026-12-06: "cant ... pick anything up in general"): the
    /// game offers "Take" only when HandsController.SupportPickup(), false for meds hands. The pickup itself is the body's PickUpState
    /// (the item moves after 0.6 s), which needs nothing of the hands.</summary>
    // (MedsController doesn't declare SupportPickup: it is AbstractHandsController's, false. Patching it on MedsController threw in
    // PatchAll and left Smoker unpatched: client 36, Joel's packs "reverted back to the beef jerky".)
    internal sealed class SmokingPickupPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player.AbstractHandsController), nameof(Player.AbstractHandsController.SupportPickup));

        [PatchPostfix]
        private static void Postfix(Player.AbstractHandsController __instance, ref bool __result)
        {
            // (a folded body: __instance may be any type; see SmokingHands)
            if (!__result && SmokingFreedom.SmokingHands != System.IntPtr.Zero && __instance != null && __instance.Pointer == SmokingFreedom.SmokingHands)
            {
                __result = true;
            }
        }
    }

    /// <summary>The body's interaction animation (a door pushed or pulled, an item taken) while the pack is smoked in the hands (Joel
    /// 2026-12-06: the door "just opens without any left hand animation"). MovementContext.SetInteractInHands plays it only when the hands'
    /// FirearmsAnimator is idle, which the smoking hands never are; the left arm's push is that body animation. Once the light-up is over
    /// (the left hand holds nothing) it is played here with the game's other conditions kept.</summary>
    internal sealed class SmokingInteractAnimPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(MovementContext), nameof(MovementContext.SetInteractInHands));

        [PatchPrefix]
        private static bool Prefix(MovementContext __instance, EInteraction interaction)
        {
            if (__instance._player == null || __instance._player.UsedSimplifiedSkeleton || !SmokingFreedom.Smoking(__instance._player))
            {
                return true;
            }

            var live = SmokeEvents.Live;
            if (live == null || !Il2CppHelpers.Same(live.Owner, __instance._player) || !live.LeftHandFree)
            {
                return true;            // (the light-up: the left hand has the lighter; the game's own check skips the animation)
            }

            var state = __instance.CurrentState != null ? __instance.CurrentState.Name : EPlayerState.None;
            if (__instance.IsInMountedState || __instance.IsSprintEnabled || __instance.IsStationaryWeaponInHands ||
                (state == EPlayerState.Jump || state == EPlayerState.JumpLanding) && EFT.UI.Gestures.GestureCommands.IsPlayerGesture(interaction))
            {
                return false;
            }

            __instance._player.RemoveLeftHandItem(2.5f);
            __instance.PlayerAnimator.AnimatedInteractions.SetInteraction(interaction);
            __instance._player.OnAnimatedInteraction(interaction);
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: {interaction} while smoking: the body's interaction animation played");
            }

            return false;
        }
    }
}

namespace Smoker.Client
{
    /// <summary>Any item applied while the pack is smoked in the hands: UseLooseLoot's "Use" off the ground, the inventory's. The game
    /// refuses them all before the hands are even asked (BaseHealthController.ReadyToApplyItem: "Inventory/PlayerIsBusy" while any meds
    /// effect runs, and the smoke is one), so client 34's hook on Player.Proceed never saw them (Joel 2026-12-06: "cant use food or drink
    /// items on the ground"). Here the cigarette makes way first (LighterRule.WhileSmokingInHands: food puts it out, meds take it to the
    /// lips) and PendingUse applies the item once the game will take it.</summary>
    internal sealed class SmokingApplyItemPatch : SmokerTargetPatch
    {
        private SmokingApplyItemPatch(System.Reflection.MethodBase target) : base(target)
        {
        }

        /// <summary>One patch per ApplyItem found (SPT 5: ModulePatch takes one target each).</summary>
        internal static void Patch()
        {
            foreach (var target in TargetMethods())
            {
                new SmokingApplyItemPatch(target).TryEnable();
            }
        }

        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            var args = new[] { typeof(EFT.InventoryLogic.Item), typeof(EFT.NetworkPackets.OneAndList<EBodyPart>), typeof(Il2CppSystem.Nullable<float>) };
            foreach (var t in new[] { typeof(EFT.HealthSystem.PlayerHealthController), typeof(EFT.HealthSystem.ClientPlayerHealthController) })
            {
                var m = AccessTools.DeclaredMethod(t, nameof(EFT.HealthSystem.PlayerHealthController.ApplyItem), args);
                if (m != null)
                {
                    yield return m;
                }
            }
        }

        [PatchPrefix]
        private static bool Prefix(object __instance, EFT.InventoryLogic.Item item, ref bool __result)
        {
            if (item == null || SmokePatch.IsPack(item) || !Comfort.Common.Singleton<GameWorld>.Instantiated)
            {
                return true;
            }

            var player = Comfort.Common.Singleton<GameWorld>.Instance.MainPlayer;
            if (player == null || !Il2CppHelpers.Same(player.HealthController, __instance) || !SmokingFreedom.Smoking(player))
            {
                return true;
            }

            if (!LighterRule.WhileSmokingInHands(player, item, item?.TryCast<EFT.InventoryLogic.Meds>() != null, null))
            {
                return true;
            }

            __result = true;            // (taken: it will be used once the cigarette has made way)
            return false;
        }
    }
}
