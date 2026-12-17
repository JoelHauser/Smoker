using SPTushonka.Reflection.Patching;
using System.Reflection;
using SPTushonka.Reflection.Il2Cpp;
using System;
using System.Collections.Generic;
using Comfort.Common;
using System.Runtime.Serialization;
using Diz.Binding;
using EFT.HealthSystem;
using EFT.UI;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The effect type the slower energy drain's icon is filed under in the game's icon table (no game effect has it).
    /// SPT 5: the table is keyed by IL2CPP types, so this is a class injected into IL2CPP (EnergyDrainIcon.Register), not the
    /// managed interface 4.1 used.</summary>
    internal sealed class SmokerSlowerEnergyDrain : Il2CppSystem.Object
    {
        public SmokerSlowerEnergyDrain(IntPtr ptr) : base(ptr)
        {
        }
    }

    /// <summary>A status icon for the cigarette's slower energy drain (EnergyDrain), where the game shows its own effects: the in-raid
    /// health panel's strip (CharacterHealthPanel) and the Head row of the inventory's health screen (EffectsPanel; the game files
    /// Exhaustion under the head). The drain is ours, not a game effect, so the panels never list it themselves: each panel's own
    /// list is built as usual and our entry added after (a postfix on the method that builds it). The icon (tools/icons/energy_icons.py,
    /// option C: bolt and hourglass, 24x22 like the game's) goes into the game's icon table (StaticIcons.EffectIcons, keyed by type)
    /// under SmokerSlowerEnergyDrain. Hover: "Energy drains 25% slower (252)": the game's own stimulator wording (seconds left).
    /// Panels only rebuild when told: Tick marks every panel we have seen for a rebuild when the drain starts, changes or ends.
    /// The in-raid strip hides itself (the game's default HUD setting): the game pulls it up for an effect that starts
    /// (IEffectTriggersUIPanel ones) and for any that ends. Ours raises no game event, so the drain's start and end pull it up the
    /// same way (BattleUIScreen.DecideHealthVisibility, which keeps the player's setting: Never stays hidden, auto-hide fades again).
    /// Without that the icon sat in a hidden strip (2026-12-05: "I still do not see our energy icon").</summary>
    internal static class EnergyDrainIcon
    {
        private const string Resource = "Smoker.Icons.energy_drain.png";
        private static Sprite _sprite;
        private static bool _loadFailed, _warned;
        private static EffectDescription _shown;
        private static DrainLine _shownLine;
        private static EnergyDrain.Dose _shownDose;
        private static float _shownPercent, _shownEnd;
        private static bool _loggedRaid, _loggedScreen;
        // panels by native pointer (IL2CPP wrappers are not unique per object); the wrapper kept to set the flag
        private static readonly List<Il2CppObjectBase> Panels = new List<Il2CppObjectBase>();
        private static bool _registered;

        /// <summary>Puts the icon key and the hover line into IL2CPP. Once, from the plugin's Load, before any panel can ask.</summary>
        public static void Register()
        {
            if (_registered)
            {
                return;
            }

            _registered = true;
            try
            {
                if (!ClassInjector.IsTypeRegisteredInIl2Cpp<SmokerSlowerEnergyDrain>())
                {
                    ClassInjector.RegisterTypeInIl2Cpp<SmokerSlowerEnergyDrain>();
                }

                if (!ClassInjector.IsTypeRegisteredInIl2Cpp<DrainLine>())
                {
                    ClassInjector.RegisterTypeInIl2Cpp<DrainLine>();
                }
            }
            catch (Exception ex)
            {
                _loadFailed = true;
                SmokerPlugin.Logger.LogWarning($"Smoker: no status icon for the slower energy drain (types not registered): {ex.Message}");
            }
        }


        /// <summary>The hover text (pure, for tests): the game's stimulator wording, the seconds left in brackets under two hours.</summary>
        internal static string Text(float percent, int secondsLeft)
        {
            var text = $"Energy drains {percent:0.#}% slower";
            return secondsLeft > 0 && secondsLeft < 7200 ? $"{text} ({secondsLeft})" : text;
        }

        /// <summary>The hover line (an IL2CPP-injected SimpleBuffDescription). One drain is shown at a time, so it reads the shown
        /// dose's numbers from statics: managed fields on an injected object live only as long as its managed wrapper.</summary>
        internal sealed class DrainLine : SimpleBuffDescription
        {
            public DrainLine(IntPtr ptr) : base(ptr)
            {
            }

            public DrainLine() : base(ClassInjector.DerivedConstructorPointer<DrainLine>())
            {
                ClassInjector.DerivedConstructorBody(this);
            }

            private static int Left => Math.Max(0, (int)Math.Round(_shownEnd - Time.time));
            public override int TimeLeft => Left;
            public override string TimeLeftDisplay => Text(_shownPercent, Left);
            public override string TimeLeftApproximatelyDisplay => Text(_shownPercent, Left);
        }

        /// <summary>Every frame (RaidTracker): a rebuild of the panels when what the icon shows has changed.</summary>
        public static void Tick()
        {
            var dose = EnergyDrain.Health != null ? EnergyDrain.Current(Time.time) : null;
            var changed = dose == null ? _shownDose != null : _shownDose == null || dose.Percent != _shownPercent || dose.End != _shownEnd;
            if (!changed)
            {
                return;
            }

            var startsOrEnds = (dose == null) != (_shownDose == null);
            _shownDose = dose;
            _shownPercent = dose?.Percent ?? 0f;
            _shownEnd = dose?.End ?? 0f;
            _shown = null;
            _shownLine = null;
            _loggedRaid = _loggedScreen = false;
            MarkPanels();
            if (startsOrEnds)
            {
                PullUp();
            }
        }

        /// <summary>The in-raid health strip shown the way the game shows it for its own effects (and marked for a rebuild).</summary>
        private static void PullUp()
        {
            var screen = MonoBehaviourSingleton<CommonUI>.Instantiated ? MonoBehaviourSingleton<CommonUI>.Instance.EftBattleUIScreen : null;
            if (screen == null || !screen.gameObject.activeSelf)
            {
                return;
            }

            var panel = screen._characterHealthPanel;
            if (panel != null)
            {
                Remember(panel);
                panel._updateRequired = true;
            }

            screen.DecideHealthVisibility(true);
        }

        /// <summary>The raid's over (or the plugin is unloading): no icon, nothing kept.</summary>
        public static void Clear()
        {
            _shownDose = null;
            _shown = null;
            _shownLine = null;
            MarkPanels();
            Panels.Clear();
        }

        /// <summary>The plugin is unloading: our entry out of the game's icon table too.</summary>
        public static void Unload()
        {
            Clear();
            try
            {
                if (_registered && !_loadFailed)
                {
                    Icons()?.Remove(Il2CppType.Of<SmokerSlowerEnergyDrain>());
                }
            }
            catch (Exception)
            {
                // the game's settings are already gone
            }
        }

        private static void MarkPanels()
        {
            for (var i = Panels.Count - 1; i >= 0; i--)
            {
                var p = Panels[i];
                if (p == null || p.WasCollected)
                {
                    Panels.RemoveAt(i);
                    continue;
                }

                var raid = p.TryCast<CharacterHealthPanel>();
                var part = raid == null ? p.TryCast<EffectsPanel>() : null;
                if (raid != null)
                {
                    raid._updateRequired = true;
                }
                else if (part != null)
                {
                    part._updateRequired = true;
                }
                else
                {
                    Panels.RemoveAt(i);    // destroyed with its screen
                }
            }
        }

        private static void Remember(Il2CppObjectBase panel)
        {
            foreach (var p in Panels)
            {
                if (p.Pointer == panel.Pointer)
                {
                    return;
                }
            }

            Panels.Add(panel);
        }

        private static Il2CppSystem.Collections.Generic.Dictionary<Il2CppSystem.Type, Sprite> Icons() =>
            EFTHardSettings.Instance?.StaticIcons?.EffectIcons?.EffectIcons;

        /// <summary>Our entry for a panel showing this player's effects, or null (no drain now, another player, no icon).</summary>
        private static EffectDescription Entry(IHealthController health)
        {
            if (_shownDose == null || health == null || !Il2CppHelpers.Same(health, EnergyDrain.Health) || !Registered())
            {
                return null;
            }

            if (_shown == null)
            {
                var dose = _shownDose;
                // the game's own constructor never runs for it (4.1 used GetUninitializedObject): a bare IL2CPP object
                var d = new EffectDescription(IL2CPP.il2cpp_object_new(Il2CppClassPointerStore<EffectDescription>.NativeClassPtr));
                d.Type = Il2CppType.Of<SmokerSlowerEnergyDrain>();
                var line = new DrainLine { Text = Text(dose.Percent, 0) };
                var buffs = new Il2CppSystem.Collections.Generic.List<SimpleBuffDescription>();
                buffs.Add(line);
                d.Buffs = buffs;
                d.OverallDuration = dose.End - dose.Start;
                d.WholeTime = Il2CppHelpers.Fn(() => Time.time - dose.Start);
                d.EffectState = Il2CppHelpers.Fn(() => EEffectState.Started);
                d.BuffType = EffectDescription.EBuffType.Regular;
                d.ExactTime = true;
                d.HiddenByOtherEffectsAllOverBodyPart = new Il2CppReferenceArray<Il2CppSystem.Type>(0);
                _shown = d;
                _shownLine = line;     // the managed wrapper of the injected line lives as long as the entry
            }

            return _shown;
        }

        /// <summary>The icon in the game's table (the table is rebuilt when the game's settings load again: checked every time).</summary>
        private static bool Registered()
        {
            var icons = Icons();
            if (!_registered || icons == null || Sprite() == null)
            {
                return false;
            }

            var key = Il2CppType.Of<SmokerSlowerEnergyDrain>();
            if (!icons.ContainsKey(key) || icons[key] == null)
            {
                icons[key] = _sprite;
            }

            return true;
        }

        private static Sprite Sprite()
        {
            if (_sprite != null || _loadFailed)
            {
                return _sprite;
            }

            try
            {
                using (var s = typeof(EnergyDrainIcon).Assembly.GetManifestResourceStream(Resource))
                {
                    if (s == null)
                    {
                        throw new InvalidOperationException($"{Resource} is not in the DLL");
                    }

                    var bytes = new byte[s.Length];
                    var read = 0;
                    while (read < bytes.Length)
                    {
                        var n = s.Read(bytes, read, bytes.Length - read);
                        if (n <= 0)
                        {
                            break;
                        }

                        read += n;
                    }

                    var tex = (new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "smoker_energy_drain", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }).KeepLoaded();
                    if (!tex.LoadImage(bytes))
                    {
                        throw new InvalidOperationException("the icon would not decode");
                    }

                    UnityEngine.Object.DontDestroyOnLoad(tex);
                    _sprite = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2 { x = 0.5f, y = 0.5f }, 100f).KeepLoaded();
                    _sprite.name = "smoker_energy_drain";
                    UnityEngine.Object.DontDestroyOnLoad(_sprite);
                }
            }
            catch (Exception ex)
            {
                _loadFailed = true;
                SmokerPlugin.Logger.LogWarning($"Smoker: no status icon for the slower energy drain: {ex.Message}");
            }

            return _sprite;
        }

        private static void Failed(Exception ex)
        {
            if (!_warned)
            {
                _warned = true;
                SmokerPlugin.Logger.LogWarning($"Smoker: the slower energy drain's status icon failed (the drain itself still works): {ex}");
            }
        }

        internal sealed class RaidPanelPatch : SmokerPatch
        {
            protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(CharacterHealthPanel), nameof(CharacterHealthPanel.UpdateActiveEffects));

            [PatchPostfix]
            private static void Postfix(CharacterHealthPanel __instance)
            {
                try
                {
                    Remember(__instance);
                    var entry = Entry(__instance._healthController);
                    var list = __instance._bindableEffects;
                    if (entry != null && list != null)
                    {
                        // 1.3.5's strip lists merged entries (stacked effects of one type), not descriptions
                        list.Add(new CharacterHealthPanel.MergedEffectIconData { Description = entry, StackCount = 1 });
                        if (!_loggedRaid)
                        {
                            _loggedRaid = true;
                            SmokerPlugin.Logger.LogInfo("Smoker: energy drain icon on the in-raid health strip");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Failed(ex);
                }
            }
        }

        internal sealed class HealthScreenPatch : SmokerPatch
        {
            protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(EffectsPanel), nameof(EffectsPanel.UpdateEffects));

            [PatchPostfix]
            private static void Postfix(EffectsPanel __instance)
            {
                try
                {
                    Remember(__instance);
                    if (__instance._bodyPart != EBodyPart.Head)
                    {
                        return;          // one icon, on the row where the game shows Exhaustion
                    }

                    var filter = __instance._effectsFilterList;
                    if (filter != null)
                    {
                        var ours = Il2CppType.Of<SmokerSlowerEnergyDrain>();
                        var listed = false;
                        var e = filter.GetEnumerator();
                        while (e.Cast<Il2CppSystem.Collections.IEnumerator>().MoveNext())
                        {
                            if (e.Current != null && e.Current.IsAssignableFrom(ours))
                            {
                                listed = true;
                                break;
                            }
                        }

                        if (!listed)
                        {
                            return;      // a panel that lists only some kinds (the healing limb picker)
                        }
                    }

                    var entry = Entry(__instance._healthController);
                    var list = __instance._bindableActiveEffects;
                    if (entry != null && list != null)
                    {
                        list.Add(entry);
                        if (!_loggedScreen)
                        {
                            _loggedScreen = true;
                            SmokerPlugin.Logger.LogInfo("Smoker: energy drain icon on the health screen (Head row)");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Failed(ex);
                }
            }
        }
    }
}
