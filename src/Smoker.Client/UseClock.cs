using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;

namespace Smoker.Client
{
    /// <summary>How long the game will keep a use of an item going: its med effect on the player, still waiting to start
    /// (its delay plus its whole work time) or running (what is left of it). 0 when there is no such effect.</summary>
    internal static class UseClock
    {
        /// <summary>The med effect of the player's use of this item, if there is one.</summary>
        public static ActiveHealthController.MedEffect Find(Player player, Item item)
        {
            var health = player != null ? player.ActiveHealthController : null;
            if (health == null || item == null)
            {
                return null;
            }

            foreach (var effect in health.Effects)
            {
                if (effect is ActiveHealthController.MedEffect use && ReferenceEquals(use.MedItem, item))
                {
                    return use;
                }
            }

            return null;
        }

        public static float SecondsLeft(Player player, Item item)
        {
            var health = player != null ? player.ActiveHealthController : null;
            if (health == null || item == null)
            {
                return 0f;
            }

            foreach (var effect in health.Effects)
            {
                if (!(effect is ActiveHealthController.MedEffect use) || !ReferenceEquals(use.MedItem, item))
                {
                    continue;
                }

                if (use.State == EEffectState.Added)
                {
                    return use.CurStateTimeLeft + use.WorkStateTime;
                }

                if (use.State == EEffectState.Started)
                {
                    return use.CurStateTimeLeft;
                }
            }

            return 0f;
        }
    }
}
