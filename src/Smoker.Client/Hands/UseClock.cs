using EFT;
using EFT.HealthSystem;
using EFT.InventoryLogic;

namespace Smoker.Client
{
    /// <summary>How long the game will keep a use of an item going: its med effect on the player, still waiting to start
    /// (its delay plus its whole work time) or running (what is left of it). 0 when there is no such effect.</summary>
    internal static class UseClock
    {
        /// <summary>A use was found on the player this session: the game's use can be followed (and shortened, for armed
        /// smoking). SPT 5 (2026-12-09): it never was in a raid (armed hand-off: "no effect"), so armed smoking, which
        /// shortens the use to the light-up and needs to find it again at the hand-off, waits for this.</summary>
        public static bool Proven { get; private set; }

        private static bool _reported;

        /// <summary>Once a session, when a smoke is running but its use can't be found: what the player's health holds.</summary>
        public static void ReportMissing(Player player, Item item, string when)
        {
            if (_reported || Proven)
            {
                return;
            }

            _reported = true;
            var parts = new System.Collections.Generic.List<string>();
            try
            {
                var active = player != null ? player.ActiveHealthController : null;
                var any = player != null ? player.HealthController : null;
                var anyObj = any != null ? new Il2CppSystem.Object(((Il2CppInterop.Runtime.InteropTypes.Il2CppObjectBase)(object)any).Pointer) : null;
                parts.Add($"HealthController {(anyObj != null ? anyObj.GetIl2CppType().FullName : "none")}" +
                          $"{(active != null && anyObj != null ? (active.Pointer == anyObj.Pointer ? " (the ActiveHealthController)" : " (NOT the ActiveHealthController)") : "")}, " +
                          $"ActiveHealthController {(active != null ? active.GetIl2CppType().FullName : "none")}");
                parts.Add($"item {(item != null ? item.TemplateId.ToString() : "none")}");
                var effects = active != null ? active.Effects : null;
                for (var i = 0; effects != null && i < effects.Count; i++)
                {
                    var e = effects[i];
                    if (e == null)
                    {
                        continue;
                    }

                    var med = e.TryCast<ActiveHealthController.MedEffect>();
                    parts.Add(med != null
                        ? $"{e.GetIl2CppType().Name} item {(med.MedItem != null ? med.MedItem.TemplateId.ToString() : "none")} same {Il2CppHelpers.Same(med.MedItem, item)} state {med.State}"
                        : e.GetIl2CppType().Name);
                }
            }
            catch (System.Exception ex)
            {
                parts.Add($"read failed: {ex.Message}");
            }

            SmokerPlugin.Logger.LogWarning($"Smoker: the smoke's use isn't on the player ({when}): {string.Join("; ", parts)}");
        }
        /// <summary>The med effect of the player's use of this item, if there is one.</summary>
        public static ActiveHealthController.MedEffect Find(Player player, Item item)
        {
            var health = player != null ? player.ActiveHealthController : null;
            if (health == null || item == null)
            {
                return null;
            }

            // (by index: foreach over the list's interface allocates)
            var effects = health.Effects;
            for (var i = 0; i < effects.Count; i++)
            {
                if (effects[i]?.TryCast<ActiveHealthController.MedEffect>() is ActiveHealthController.MedEffect use && Il2CppHelpers.Same(use.MedItem, item))
                {
                    Proven = true;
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

            var effects = health.Effects;
            for (var i = 0; i < effects.Count; i++)
            {
                if (!(effects[i]?.TryCast<ActiveHealthController.MedEffect>() is ActiveHealthController.MedEffect use) || !Il2CppHelpers.Same(use.MedItem, item))
                {
                    continue;
                }

                Proven = true;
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
