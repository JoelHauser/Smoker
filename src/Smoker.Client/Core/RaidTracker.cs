using System;
using System.Linq;
using Comfort.Common;
using EFT;
using EFT.Communications;
using EFT.HealthSystem;
using EFT.InventoryLogic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Follows your raids. At the start: the game's lighter and tool models are loaded (GameModels) and every
    /// cigarette is watched for (finished uses, and weapon-down light-ups: LightEffects) (the item's energy, hydration and painkiller the game applies itself; this only
    /// reports what is left in the pack). At the end: an armed cigarette and any smoking sound are cleaned up. The hideout
    /// isn't a raid.</summary>
    internal sealed class RaidTracker : MonoBehaviour
    {
        public RaidTracker(System.IntPtr pointer) : base(pointer) { }

        private GameWorld _raid;
        private ActiveHealthController _health;
        private GameWorld _reported;            // the last world the log has a line about (one line per world)
        private static bool _pumpFailed;
        private bool _failed;
        private Coroutine _warmup;             // SmokeWarmup: the first cigarette's makings, as the raid starts
        private static RaidTracker _live;      // (the one tracker following a raid: SmokedNow)

        private void Start() => SmokerPlugin.Logger.LogInfo("Smoker: raid tracker running");

        private void Update()
        {
            // our clips over the snack's (SPT 5), placed before the animators run this frame
            VirtualOverride.TickAll();
            IkTrace.MainThread = Environment.CurrentManagedThreadId;
            if (KeyPress.Down(SmokerPlugin.SpotKey.Value))
            {
                SpotCapture.Run(this);
            }

            try
            {
                Follow();
            }
            catch (Exception ex)
            {
                if (!_failed)
                {
                    _failed = true;
                    SmokerPlugin.Logger.LogError($"Smoker: raid tracker failed, raid cleanup is off until restart: {ex}");
                }
            }

            try
            {
                // the hands the folded CanInteract/SupportPickup patches compare against (SmokingFreedom.SmokingHands)
                SmokingFreedom.Refresh(Comfort.Common.Singleton<GameWorld>.Instantiated ? YourPlayer(Comfort.Common.Singleton<GameWorld>.Instance) : null);
            }
            catch (Exception)
            {
                SmokingFreedom.SmokingHands = IntPtr.Zero;
            }

            try
            {
                PackArt.Pump();
            }
            catch (Exception ex)
            {
                if (!_pumpFailed)
                {
                    _pumpFailed = true;
                    SmokerPlugin.Logger.LogWarning($"Smoker: pack artwork pump failed: {ex.Message}");
                }
            }

            try
            {
                EnergyDrainIcon.Tick();
            }
            catch (Exception ex)
            {
                if (!_iconFailed)
                {
                    _iconFailed = true;
                    SmokerPlugin.Logger.LogWarning($"Smoker: the slower energy drain's status icon stopped updating: {ex}");
                }
            }
        }

        private bool _iconFailed;

        private void OnDestroy() => End();

        private void Follow()
        {
            var world = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
            var player = YourPlayer(world);
            var raid = player != null && player.ActiveHealthController != null && IsRaid(world) ? world : null;
            // (by reference: the game destroys the world as it lets it go, and a destroyed object counts as null to Unity's ==, so
            // the end of a raid went unseen)
            if (!(_raid is null) && !Il2CppHelpers.Same(raid, _raid))
            {
                End();
            }

            if (raid == null)
            {
                Explain(world, player);
                return;
            }

            if (_raid == null)
            {
                Begin(raid, player);
            }

            SmokeStart.Keys(player);
        }

        /// <summary>Your own player in this world: the main player, or (before it is set, or in Fika) the live player that is yours.</summary>
        private static Player YourPlayer(GameWorld world)
        {
            if (world == null)
            {
                return null;
            }

            // (Unity's == null, not ??: a destroyed player compares equal to null only through the overload)
            var player = world.MainPlayer;
            if (player == null)
            {
                player = world.AllAlivePlayersList?.FirstOrDefault(p => p != null && p.IsYourPlayer);
            }

            return player != null && player.IsYourPlayer ? player : null;
        }

        private static bool IsRaid(GameWorld world) =>
            !string.IsNullOrEmpty(world.LocationId) && !world.LocationId.Equals("hideout", StringComparison.OrdinalIgnoreCase);

        /// <summary>Once per world, why it isn't followed (no player of yours yet, or not a raid).</summary>
        private void Explain(GameWorld world, Player player)
        {
            if (world == null)
            {
                _reported = null;           // (a world that is gone isn't kept hold of)
                return;
            }

            if (Il2CppHelpers.Same(world, _reported))
            {
                return;
            }

            _reported = world;
            SmokerPlugin.Logger.LogInfo(player == null
                ? $"Smoker: world '{world.LocationId}' has no player of yours yet"
                : $"Smoker: not following '{world.LocationId}' (health {player.ActiveHealthController != null}, a raid: {IsRaid(world)})");
        }

        private void Begin(GameWorld raid, Player player)
        {
            _raid = raid;
            _reported = raid;
            _health = player.ActiveHealthController;
            _health.EffectResidualEvent += OnEffectEnded;
            _live = this;
            EnergyDrain.Clear();
            StartTimer.NewRaid();
            GameModels.PreloadLighter();
            GameModels.PreloadTools();
            GameModels.PreloadPacks();
            _warmup = StartCoroutine(SmokeWarmup.Run(player));
            SmokerPlugin.Logger.LogInfo($"Smoker: raid on '{raid.LocationId}' started");
        }

        private void End()
        {
            if (_raid is null)
            {
                return;
            }

            if (_warmup != null)
            {
                StopCoroutine(_warmup);
                _warmup = null;
            }

            var health = _health;
            _raid = null;
            if (ReferenceEquals(_live, this))
            {
                _live = null;
            }
            _health = null;
            if (health != null)
            {
                health.EffectResidualEvent -= OnEffectEnded;
            }

            ArmedSmoke.EndAll();
            EnergyDrain.Clear();
            SmokeStart.Reset();
            SmokeAudio.Silence();
            PendingUse.Cancel();
            PackRefund.Forget();
            ClipLibrary.TakeRoll(null);         // (forgets the pack the last hands setup rolled for)
        }

        /// <summary>An effect on your player ended: a pack's use that ran its course (not cancelled) is a cigarette smoked.</summary>
        private void OnEffectEnded(IHealthEffect effect)
        {
            if (_health == null || !(effect?.TryCast<ActiveHealthController.MedEffect>() is ActiveHealthController.MedEffect use) || use._interrupted || !SmokePatch.IsPack(use.MedItem))
            {
                return;
            }

            try
            {
                Smoked(use.MedItem);
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogError($"Smoker: after a cigarette: {ex}");
            }
        }

        /// <summary>A weapon-down cigarette given its effects at the light-up (LightEffects): counted as smoked now, as a finished one
        /// is (its use will end as interrupted, so OnEffectEnded skips it).</summary>
        internal static void SmokedNow(Item pack)
        {
            var live = _live;
            if (live == null || live._health == null || pack == null)
            {
                return;
            }

            live.Smoked(pack);
        }

        private void Smoked(Item pack)
        {
            EnergyDrain.Smoked(pack, _health, Time.time);
            if (SmokerPlugin.Notifications.Value && pack?.TryCast<FoodDrink>() is FoodDrink food)
            {
                NotificationManager.DisplayMessageNotification($"{UMath.FloorToInt(food.FoodDrinkComponent.HpPercent)} left in the pack",
                    ENotificationDurationType.Default, ENotificationIconType.Default);
            }
        }
    }
}
