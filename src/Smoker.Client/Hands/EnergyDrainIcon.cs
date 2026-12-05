using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Comfort.Common;
using Diz.Binding;
using EFT.HealthSystem;
using EFT.UI;
using EFT.UI.Health;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The effect type the slower energy drain's icon is filed under in the game's icon table (no game effect has it).</summary>
    internal interface ISmokerSlowerEnergyDrain
    {
    }

    /// <summary>A status icon for the cigarette's slower energy drain (EnergyDrain), where the game shows its own effects: the in-raid
    /// health panel's strip (CharacterHealthPanel) and the Head row of the inventory's health screen (EffectsPanel; the game files
    /// Exhaustion under the head). The drain is ours, not a game effect, so the panels never list it themselves: each panel's own
    /// list is built as usual and our entry added after (a postfix on the method that builds it). The icon (tools/icons/energy_icons.py,
    /// option C: bolt and hourglass, 24x22 like the game's) goes into the game's icon table (StaticIcons.EffectIcons, keyed by type)
    /// under ISmokerSlowerEnergyDrain. Hover: "Energy drains 25% slower (252)": the game's own stimulator wording (seconds left).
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
        private static EnergyDrain.Dose _shownDose;
        private static float _shownPercent, _shownEnd;
        private static bool _loggedRaid, _loggedScreen;
        private static readonly List<WeakReference> Panels = new List<WeakReference>();

        private static readonly AccessTools.FieldRef<CharacterHealthPanel, IHealthController> RaidHealth =
            AccessTools.FieldRefAccess<CharacterHealthPanel, IHealthController>("_healthController");
        private static readonly AccessTools.FieldRef<CharacterHealthPanel, BindableList<EffectDescription>> RaidList =
            AccessTools.FieldRefAccess<CharacterHealthPanel, BindableList<EffectDescription>>("_bindableEffects");
        private static readonly AccessTools.FieldRef<CharacterHealthPanel, bool> RaidDirty =
            AccessTools.FieldRefAccess<CharacterHealthPanel, bool>("_updateRequired");
        private static readonly AccessTools.FieldRef<EffectsPanel, IHealthController> PartHealth =
            AccessTools.FieldRefAccess<EffectsPanel, IHealthController>("_healthController");
        private static readonly AccessTools.FieldRef<EffectsPanel, BindableList<EffectDescription>> PartList =
            AccessTools.FieldRefAccess<EffectsPanel, BindableList<EffectDescription>>("_bindableActiveEffects");
        private static readonly AccessTools.FieldRef<EffectsPanel, EBodyPart> PartBody =
            AccessTools.FieldRefAccess<EffectsPanel, EBodyPart>("_bodyPart");
        private static readonly AccessTools.FieldRef<EffectsPanel, IEnumerable<Type>> PartFilter =
            AccessTools.FieldRefAccess<EffectsPanel, IEnumerable<Type>>("_effectsFilterList");
        private static readonly AccessTools.FieldRef<EffectsPanel, bool> PartDirty =
            AccessTools.FieldRefAccess<EffectsPanel, bool>("_updateRequired");

        /// <summary>The hover text (pure, for tests): the game's stimulator wording, the seconds left in brackets under two hours.</summary>
        internal static string Text(float percent, int secondsLeft)
        {
            var text = $"Energy drains {percent:0.#}% slower";
            return secondsLeft > 0 && secondsLeft < 7200 ? $"{text} ({secondsLeft})" : text;
        }

        private sealed class DrainLine : SimpleBuffDescription
        {
            private readonly float _percent, _end;

            public DrainLine(float percent, float end) : base(Text(percent, 0))
            {
                _percent = percent;
                _end = end;
            }

            public override int TimeLeft => Mathf.Max(0, Mathf.RoundToInt(_end - Time.time));
            public override string TimeLeftDisplay => Text(_percent, TimeLeft);
            public override string TimeLeftApproximatelyDisplay => Text(_percent, TimeLeft);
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
                RaidDirty(panel) = true;
            }

            screen.DecideHealthVisibility(true);
        }

        /// <summary>The raid's over (or the plugin is unloading): no icon, nothing kept.</summary>
        public static void Clear()
        {
            _shownDose = null;
            _shown = null;
            MarkPanels();
            Panels.Clear();
        }

        /// <summary>The plugin is unloading: our entry out of the game's icon table too.</summary>
        public static void Unload()
        {
            Clear();
            try
            {
                Icons()?.Remove(typeof(ISmokerSlowerEnergyDrain));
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
                var p = Panels[i].Target;
                if (p is CharacterHealthPanel raid && raid != null)
                {
                    RaidDirty(raid) = true;
                }
                else if (p is EffectsPanel part && part != null)
                {
                    PartDirty(part) = true;
                }
                else
                {
                    Panels.RemoveAt(i);
                }
            }
        }

        private static void Remember(object panel)
        {
            foreach (var w in Panels)
            {
                if (ReferenceEquals(w.Target, panel))
                {
                    return;
                }
            }

            Panels.Add(new WeakReference(panel));
        }

        private static Dictionary<Type, Sprite> Icons() => EFTHardSettings.Instance?.StaticIcons?.EffectIcons?.EffectIcons;

        /// <summary>Our entry for a panel showing this player's effects, or null (no drain now, another player, no icon).</summary>
        private static EffectDescription Entry(IHealthController health)
        {
            if (_shownDose == null || health == null || !ReferenceEquals(health, EnergyDrain.Health) || !Registered())
            {
                return null;
            }

            if (_shown == null)
            {
                var dose = _shownDose;
                var d = (EffectDescription)FormatterServices.GetUninitializedObject(typeof(EffectDescription));
                d.Type = typeof(ISmokerSlowerEnergyDrain);
                d.Buffs = new List<SimpleBuffDescription> { new DrainLine(dose.Percent, dose.End) };
                d.OverallDuration = dose.End - dose.Start;
                d.WholeTime = () => Time.time - dose.Start;
                d.EffectState = () => EEffectState.Started;
                d.BuffType = EffectDescription.EBuffType.Regular;
                d.ExactTime = true;
                d.HiddenByOtherEffectsAllOverBodyPart = Array.Empty<Type>();
                _shown = d;
            }

            return _shown;
        }

        /// <summary>The icon in the game's table (the table is rebuilt when the game's settings load again: checked every time).</summary>
        private static bool Registered()
        {
            var icons = Icons();
            if (icons == null || Sprite() == null)
            {
                return false;
            }

            if (!icons.TryGetValue(typeof(ISmokerSlowerEnergyDrain), out var have) || have == null)
            {
                icons[typeof(ISmokerSlowerEnergyDrain)] = _sprite;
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

                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "smoker_energy_drain", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                    if (!tex.LoadImage(bytes))
                    {
                        throw new InvalidOperationException("the icon would not decode");
                    }

                    UnityEngine.Object.DontDestroyOnLoad(tex);
                    _sprite = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    _sprite.name = "smoker_energy_drain";
                    UnityEngine.Object.DontDestroyOnLoad(_sprite);
                }
            }
            catch (Exception ex)
            {
                _loadFailed = true;
                SmokerPlugin.Log.LogWarning($"Smoker: no status icon for the slower energy drain: {ex.Message}");
            }

            return _sprite;
        }

        private static void Failed(Exception ex)
        {
            if (!_warned)
            {
                _warned = true;
                SmokerPlugin.Log.LogWarning($"Smoker: the slower energy drain's status icon failed (the drain itself still works): {ex}");
            }
        }

        [HarmonyPatch(typeof(CharacterHealthPanel), nameof(CharacterHealthPanel.UpdateActiveEffects))]
        private static class RaidPanelPatch
        {
            [HarmonyPostfix]
            private static void Postfix(CharacterHealthPanel __instance)
            {
                try
                {
                    Remember(__instance);
                    var entry = Entry(RaidHealth(__instance));
                    var list = RaidList(__instance);
                    if (entry != null && list != null)
                    {
                        list.Add(entry);
                        if (!_loggedRaid)
                        {
                            _loggedRaid = true;
                            SmokerPlugin.Log.LogInfo("Smoker: energy drain icon on the in-raid health strip");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Failed(ex);
                }
            }
        }

        [HarmonyPatch(typeof(EffectsPanel), nameof(EffectsPanel.UpdateEffects))]
        private static class HealthScreenPatch
        {
            [HarmonyPostfix]
            private static void Postfix(EffectsPanel __instance)
            {
                try
                {
                    Remember(__instance);
                    if (PartBody(__instance) != EBodyPart.Head)
                    {
                        return;          // one icon, on the row where the game shows Exhaustion
                    }

                    var filter = PartFilter(__instance);
                    if (filter != null)
                    {
                        foreach (var f in filter)
                        {
                            if (f.IsAssignableFrom(typeof(ISmokerSlowerEnergyDrain)))
                            {
                                filter = null;
                                break;
                            }
                        }

                        if (filter != null)
                        {
                            return;      // a panel that lists only some kinds (the healing limb picker)
                        }
                    }

                    var entry = Entry(PartHealth(__instance));
                    var list = PartList(__instance);
                    if (entry != null && list != null)
                    {
                        list.Add(entry);
                        if (!_loggedScreen)
                        {
                            _loggedScreen = true;
                            SmokerPlugin.Log.LogInfo("Smoker: energy drain icon on the health screen (Head row)");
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
