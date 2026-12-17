using EFT;
using EFT.InventoryLogic;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The mode toggle key pressed with a cigarette lit (Joel 2026-12-06): this cigarette changes over too, not only the next one.
    /// Weapon up: SmokeEvents.SwitchToArmed (in the light-up, the usual handoff; while smoking, at the next drag with the cigarette at the
    /// lips), then the lips take it to the armed corner. Weapon down: ArmedSmoke.RequestLower, which uses a pack again as a "resume": the
    /// hands come up on a drag and take the cigarette from the lips with its burn (SmokeEvents' resume steps). That use costs no
    /// cigarette and gives no effects (PackRefund, SmokeDurationPatch: the cigarette was already counted at its handoff).
    /// Your own player only; others in Fika see the use, not the switch.</summary>
    internal static class SmokeSwitch
    {
        /// <summary>A weapon-down switch under way: from the pack's use being asked for until the hands have the cigarette.</summary>
        internal sealed class Resume
        {
            public FoodDrink Pack;
            public ArmedSmoke From;
            public float Seconds;       // burn left when it was asked for
            public int Grip;
            public bool Golden;         // the lit cigarette's own (the pack already counts the next one: asking it again rolls that one)
            public uint Seed;
            public float AskedAt;
            public bool Started;        // the game applied the pack (SmokePatch)
        }

        public static Resume Pending { get; private set; }

        /// <summary>The use of this pack is the resume (not a new cigarette).</summary>
        public static bool IsResume(Item item) => Pending != null && item != null && Il2CppHelpers.Same(Pending.Pack, item);

        /// <summary>The resume for a hands controller being dressed now (HandsSetup), or null.</summary>
        public static Resume For(Item item) => IsResume(item) ? Pending : null;

        /// <summary>The toggle key flipped the mode to `to`. Null: no cigarette lit, nothing to change over. "": this cigarette changes over
        /// too. Otherwise why it can't (it stays as it is; the setting is for the next one).</summary>
        public static string Try(Player player, SmokingMode to)
        {
            if (player == null)
            {
                return null;
            }

            if (to == SmokingMode.WeaponReady)
            {
                var live = SmokeEvents.Live;
                if (live == null || !Il2CppHelpers.Same(live.Owner, player) || !live.SmokingNow)
                {
                    return null;
                }

                return live.SwitchToArmed() ?? "";
            }

            var armed = ArmedSmoke.Current;
            if (armed == null || !armed.Owns(player) || !armed.HasCigarette)
            {
                return null;
            }

            return armed.RequestLower() ?? "";
        }

        /// <summary>ArmedSmoke: use a pack on your body for the rest of this cigarette. Null when the game was asked; else why not.</summary>
        public static string BeginResume(Player player, ArmedSmoke from, float seconds, int grip)
        {
            if (Pending != null)
            {
                return "already changing over";
            }

            var pack = SmokeStart.PackForResume(player, out var why);
            if (pack == null)
            {
                return why;
            }

            Pending = new Resume { Pack = pack, From = from, Seconds = seconds, Grip = grip, Golden = from.Golden, Seed = from.Seed, AskedAt = Time.time };
            why = SmokeStart.UseLowered(player, pack);
            if (why != null)
            {
                Pending = null;
            }

            return why;
        }

        /// <summary>The hands have it, or the switch was given up.</summary>
        public static void Done() => Pending = null;

        public static void Clear(ArmedSmoke from)
        {
            if (Pending != null && Il2CppHelpers.Same(Pending.From, from))
            {
                Pending = null;
            }
        }

        /// <summary>The raid is over.</summary>
        public static void Reset() => Pending = null;
    }
}
