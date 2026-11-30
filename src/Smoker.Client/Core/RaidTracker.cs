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
    /// finished cigarette is watched for. Each one finished gives its buzz (the variant's buff set, else the standard one;
    /// the item's energy, hydration and painkiller the game applies itself). At the end: an armed cigarette and any smoking
    /// sound are cleaned up. The hideout isn't a raid.</summary>
    internal sealed class RaidTracker : MonoBehaviour
    {
        public const string StandardBuzz = "Buffs_Smoker_Calm";

        private GameWorld _raid;
        private ActiveHealthController _health;
        private GameWorld _reported;            // the last world the log has a line about (one line per world)
        private bool _failed;

        private void Start() => SmokerPlugin.Log.LogInfo("Smoker: raid tracker running");

        private void Update()
        {
            try
            {
                Follow();
            }
            catch (Exception ex)
            {
                if (!_failed)
                {
                    _failed = true;
                    SmokerPlugin.Log.LogError($"Smoker: raid tracker failed, buzz and raid cleanup are off until restart: {ex}");
                }
            }
        }

        private void OnDestroy() => End();

        private void Follow()
        {
            var world = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
            var player = YourPlayer(world);
            var raid = player != null && player.ActiveHealthController != null && IsRaid(world) ? world : null;
            if (_raid != null && !ReferenceEquals(raid, _raid))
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
            if (world == null || ReferenceEquals(world, _reported))
            {
                return;
            }

            _reported = world;
            SmokerPlugin.Log.LogInfo(player == null
                ? $"Smoker: world '{world.LocationId}' has no player of yours yet"
                : $"Smoker: not following '{world.LocationId}' (health {player.ActiveHealthController != null}, a raid: {IsRaid(world)})");
        }

        private void Begin(GameWorld raid, Player player)
        {
            _raid = raid;
            _reported = raid;
            _health = player.ActiveHealthController;
            _health.EffectResidualEvent += OnEffectEnded;
            GameModels.PreloadLighter();
            GameModels.PreloadTools();
            SmokerPlugin.Log.LogInfo($"Smoker: raid on '{raid.LocationId}' started");
        }

        private void End()
        {
            if (_raid == null)
            {
                return;
            }

            ArmedSmoke.EndAll();
            SmokeAudio.Silence();
            if (_health != null)
            {
                _health.EffectResidualEvent -= OnEffectEnded;
            }

            _raid = null;
            _health = null;
        }

        /// <summary>An effect on your player ended: a pack's use that ran its course (not cancelled) is a cigarette smoked.</summary>
        private void OnEffectEnded(IHealthEffect effect)
        {
            if (_health == null || !(effect is ActiveHealthController.MedEffect use) || use._interrupted || !SmokePatch.IsPack(use.MedItem))
            {
                return;
            }

            try
            {
                Smoked(use.MedItem);
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogError($"Smoker: the buzz after a cigarette failed: {ex}");
            }
        }

        private void Smoked(Item pack)
        {
            var variant = Backend.VariantOf(pack?.TemplateId.ToString());
            _health.TryDoExternalBuff(!string.IsNullOrEmpty(variant?.BuffSet) ? variant.BuffSet : StandardBuzz);
            if (SmokerPlugin.ShowSmokeInfo.Value && pack is FoodDrink food)
            {
                NotificationManager.DisplayMessageNotification($"{Mathf.FloorToInt(food.FoodDrinkComponent.HpPercent)} left in the pack",
                    ENotificationDurationType.Default, ENotificationIconType.Default);
            }
        }
    }
}
