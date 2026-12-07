using EFT;

namespace Smoker.Client
{
    /// <summary>Whether a smoke still owns the hands prefab it was dressed on. The game sets the prefab up a moment before
    /// the player's hands are its controller, and it is pooled and reused afterwards, so: before the hands were ever the
    /// smoke's, it waits; once they were and have moved on (another item, the weapon), or the prefab went back to the pool,
    /// or (optionally) the player died, the smoke is over.</summary>
    internal sealed class HandsClaim
    {
        /// <summary>The player's hands have been this smoke's controller at least once.</summary>
        public bool Taken { get; private set; }

        public void Reset() => Taken = false;

        public bool Holds(WeaponPrefab prefab, Player owner, Player.MedsController controller, bool endOnDeath)
        {
            if (prefab != null && prefab.IsInPool)
            {
                return false;
            }

            if (owner == null || controller == null)
            {
                return !Taken;
            }

            // dead: the hands controller isn't guaranteed to change, but nothing may keep burning, smoking or lit
            if (endOnDeath && owner.HealthController != null && !owner.HealthController.IsAlive)
            {
                return false;
            }

            if (Il2CppHelpers.Same(owner.HandsController, controller))
            {
                Taken = true;
                return true;
            }

            return !Taken;
        }
    }
}
