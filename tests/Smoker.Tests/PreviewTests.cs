using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The Overall tab's character smoking along (PreviewSmoke, 2026-12-06). Unity isn't running here, so these read the
    /// compiled code: the preview only ever reads the smoke in your hands (no sound, no health effect, no use or pack touched: opening
    /// the tab can't take a cigarette or apply anything twice), and the burn it mirrors is copied whole.</summary>
    public class PreviewTests
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        [Fact]
        public void PreviewNeverPlaysSoundsOrTouchesTheUse()
        {
            var forbidden = new[] { "SmokeAudio", "ActiveHealthController", "MedEffect", "InventoryController", "PackRefund", "UseClock",
                "SmokeSwitch", "ArmedSmoke", "EnergyDrain", "SmokeBuffs", "PackEffects" };
            var touched = Il.Members("PreviewSmoke", Il.Calls).Select(m => m.Type).ToList();
            Assert.NotEmpty(touched);
            foreach (var name in forbidden)
            {
                Assert.DoesNotContain(name, touched);
            }

            // the only thing of the live smoke it reaches is SmokeEvents' read-only preview members
            var events = Il.Members("PreviewSmoke", Il.Calls).Where(m => m.Type == "SmokeEvents").Select(m => m.Name).Distinct().ToList();
            Assert.NotEmpty(events);
            Assert.All(events, n => Assert.Contains(n, new[] { "get_Draws", "get_Exhales", "get_BurnNow", "get_EmberShown", "get_CigaretteAway", "get_Over" }));
        }

        [Fact]
        public void PreviewNeverWritesTheLiveSmoke()
        {
            var stored = Il.Members("PreviewSmoke", Il.Stores).Where(m => m.Type != "PreviewSmoke").Select(m => m.Type + "." + m.Name).ToList();
            Assert.Empty(stored);
        }

        [Fact]
        public void BurnCopyCarriesEveryPieceOfState()
        {
            // what a cigarette's burn is: every field Reset, Update or TapAsh writes. CopyTo (the armed hand-over and the preview) must carry
            // each, or the copy drifts from the one being smoked (the references to its own parts are made by For, not copied)
            var state = new HashSet<string>(new[] { "Reset", "Update", "TapAsh" }.SelectMany(n => Il.Members("CigaretteBurn", Il.Stores, n))
                .Where(m => m.Type == "CigaretteBurn").Select(m => m.Name));
            var copied = new HashSet<string>(Il.Members("CigaretteBurn", Il.Stores, "CopyTo").Where(m => m.Type == "CigaretteBurn").Select(m => m.Name));
            Assert.NotEmpty(state);
            var missing = state.Where(f => !copied.Contains(f) && !f.StartsWith("<")).OrderBy(n => n).ToList();
            // (backing fields of auto-properties: <Burnt>k__BackingField etc. are set through their setters in CopyTo)
            var props = state.Where(f => f.StartsWith("<")).Select(f => f.Substring(1, f.IndexOf('>') - 1)).ToList();
            var setters = new HashSet<string>(Il.Members("CigaretteBurn", Il.Calls, "CopyTo").Where(m => m.Name.StartsWith("set_")).Select(m => m.Name.Substring(4)));
            missing.AddRange(props.Where(p => !setters.Contains(p)));
            Assert.True(missing.Count == 0, "CopyTo leaves out: " + string.Join(", ", missing));
        }

        // (the patch targets, PlayerModelLoader.CreateWeapon / Clear / _weaponPrefab, are named with nameof in PreviewPatch: a client
        // build fails if EFT renames them)
    }
}
