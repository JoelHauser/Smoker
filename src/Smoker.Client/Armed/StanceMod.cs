using System;
using System.Reflection;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Fontaine's Stance Overhaul, if it is installed (read from 0.1.1, decompiled 2026-11-29; reflection only, nothing of
    /// it is changed or called but two getters). It moves the weapon in a prefix of Player.IkProcess, before the arm IK reads the
    /// weapon's markers: Smoker's postfix there finds the grip of the stance as it is, so a hand leaves from it and returns to it
    /// already. What needs knowing: which stance (a raised or drawn-in weapon stands where the hand would show the
    /// cigarette), a change of stance, and that in the pistol patrol stance the mod takes the left hand itself through
    /// Player.LeftHandInteractionTarget (an object named below), the field doors use.</summary>
    internal static class StanceMod
    {
        private const string Guid = "com.fontaine.spt-stance-overhaul";
        private const string LeftHandMarker = "ProceduralLeftHandTarget";
        private static bool _looked, _failed;
        private static FieldInfo _instance;
        private static Func<object, string> _stance, _chosen;
        private static Func<object, (float patrol, float shortStock)> _weights;
        private static string[] _names;
        private static object[] _values;

        private static string Name(object value)
        {
            for (var i = 0; i < _names.Length; i++)
            {
                if (_values[i].Equals(value))
                {
                    return _names[i];
                }
            }

            return "None";
        }

        public static bool Present
        {
            get
            {
                Find();
                return _stance != null && !_failed;
            }
        }

        private static void Find()
        {
            if (_looked)
            {
                return;
            }

            _looked = true;
            try
            {
                if (!IL2CPPChainloader.Instance.Plugins.TryGetValue(Guid, out var info) || info.Instance == null)
                {
                    return;
                }

                var plugin = info.Instance.GetType();
                _instance = Il2CppFields.Field(plugin, "StanceControllerInstance");
                var getter = _instance != null ? AccessTools.PropertyGetter(_instance.FieldType, "CurrentStanceType") : null;
                if (_instance == null || !_instance.IsStatic || getter == null || !getter.ReturnType.IsEnum)
                {
                    SmokerPlugin.Logger.LogInfo($"Smoker: Stance Overhaul {info.Metadata.Version} isn't the version known: armed gestures go by the game's own state only");
                    return;
                }

                _names = Enum.GetNames(getter.ReturnType);
                _values = new object[_names.Length];           // (boxed once: this is asked every frame)
                Enum.GetValues(getter.ReturnType).CopyTo(_values, 0);
                _stance = o => Name(getter.Invoke(o, null));
                // (2026-12-04: CurrentStanceType says None while the chosen stance is held back (an aim settling, a reload pausing it, an item
                // in the hands) or eases out, with the weapon still visibly in it: a look began "in patrol". The chosen stance and the pose
                // weights say what the player has asked for and what is seen. Optional: without them, the active stance alone.)
                try
                {
                    var handler = Il2CppFields.Field(_instance.FieldType, "_inputHandler");
                    var state = Il2CppFields.Field(_instance.FieldType, "_stanceState");
                    var chosen = handler != null ? Il2CppFields.Field(handler.FieldType, "_chosen") : null;
                    var type = chosen != null ? AccessTools.PropertyGetter(chosen.FieldType, "StanceType") : null;
                    var weight = state != null ? AccessTools.Method(state.FieldType, "GetPoseWeight") : null;
                    if (handler != null && chosen != null && type != null)
                    {
                        _chosen = o =>
                        {
                            var h = handler.GetValue(o);
                            var c = h != null ? chosen.GetValue(h) : null;
                            return c != null ? Name(type.Invoke(c, null)) : "None";
                        };
                    }

                    if (state != null && weight != null)
                    {
                        // (the arguments made once: this is asked every frame of an armed smoke)
                        var patrol = new[] { Enum.Parse(getter.ReturnType, "PatrolStance") };
                        var shortStock = new[] { Enum.Parse(getter.ReturnType, "ShortStock") };
                        _weights = o =>
                        {
                            var st = state.GetValue(o);
                            return st == null ? (0f, 0f) : ((float)weight.Invoke(st, patrol), (float)weight.Invoke(st, shortStock));
                        };
                    }
                }
                catch (Exception ex)
                {
                    _chosen = null;
                    _weights = null;
                    SmokerPlugin.Logger.LogInfo($"Smoker: Stance Overhaul's chosen stance can't be read ({ex.Message}): its active stance only");
                }

                SmokerPlugin.Logger.LogInfo($"Smoker: Stance Overhaul {info.Metadata.Version} found: armed gestures follow its stances" +
                                         $"{(_chosen != null && _weights != null ? " (active, chosen and shown)" : " (active only)")}");
            }
            catch (Exception ex)
            {
                _failed = true;
                SmokerPlugin.Logger.LogInfo($"Smoker: Stance Overhaul can't be read ({ex.Message}): armed gestures go by the game's own state only");
            }
        }

        private static int _frame = -1;
        private static string _now = "None", _wanted = "None";
        private static float _patrolW, _shortW;

        /// <summary>The stance in force ("None" without the mod, or standing normally), looked up once a frame.</summary>
        public static string Current
        {
            get
            {
                Read();
                return _now;
            }
        }

        /// <summary>The stance the player has chosen (held even while the mod holds it back for an aim, a reload or an item).</summary>
        public static string Chosen
        {
            get
            {
                Read();
                return _wanted;
            }
        }

        private static void Read()
        {
            if (!Present)
            {
                _now = _wanted = "None";
                _patrolW = _shortW = 0f;
                return;
            }

            if (_frame == Time.frameCount)
            {
                return;
            }

            _frame = Time.frameCount;
            try
            {
                var o = _instance.GetValue(null);
                _now = o != null ? _stance(o) : "None";
                _wanted = o != null && _chosen != null ? _chosen(o) : "None";
                (_patrolW, _shortW) = o != null && _weights != null ? _weights(o) : (0f, 0f);
            }
            catch (Exception ex)
            {
                _failed = true;
                _now = _wanted = "None";
                _patrolW = _shortW = 0f;
                SmokerPlugin.Logger.LogInfo($"Smoker: Stance Overhaul stopped answering ({ex.Message})");
            }
        }

        /// <summary>Above this share of a pose the weapon is visibly in it (the pose weights run 0..1 through the enter / exit curves).</summary>
        private const float Shown = 0.03f;

        /// <summary>Why the left hand may not take the cigarette out for a look now, or null. Joel 2026-12-04: none in the patrol stance or the
        /// short brace (0.1.1's "Short-Stocking", ShortStock), whether it is the active stance, the chosen one held back for a moment, or still
        /// seen easing in or out; nor where the weapon stands in front of the face (ShowsCigarette). Every look's start and every frame of
        /// one ask this; drags and the puffs in the lips go on.</summary>
        public static string BlocksLook()
        {
            Read();
            if (_now == "PatrolStance" || _now == "ShortStock")
            {
                return $"stance {_now}";
            }

            if (_wanted == "PatrolStance" || _wanted == "ShortStock")
            {
                return $"stance {_wanted} chosen (active: {_now})";
            }

            if (_patrolW > Shown)
            {
                return $"patrol pose shown {_patrolW:0.00} (active: {_now})";
            }

            if (_shortW > Shown)
            {
                return $"short-stock pose shown {_shortW:0.00} (active: {_now})";
            }

            return ShowsCigarette(_now) ? null : $"stance {_now}: the weapon is in the way";
        }

        /// <summary>For the diagnostics: what was read this frame.</summary>
        public static string Describe()
        {
            Read();
            return Present ? $"active {_now}, chosen {_wanted}, patrol pose {_patrolW:0.00}, short-stock pose {_shortW:0.00}" : "no Stance Overhaul";
        }

        /// <summary>Whether a drag can be done cleanly with the weapon held so. The final toss isn't held back by it: a burnt-out
        /// butt doesn't wait for the player to change stance.</summary>
        public static bool ShowsCigarette(string stance)
        {
            switch (stance)
            {
                case "HighReady":           // the weapon stands up in front of the face, its support hand beside the mouth
                case "ShortStock":          // and drawn in to it
                case "PistolCompress":
                case "ActiveAiming":
                case "Aiming":
                case "LeftShoulder":
                case "Melee":
                case "Mounting":
                    return false;
                default:
                    return true;            // None, LowReady, PatrolStance
            }
        }

        /// <summary>The left hand's interaction target is the stance mod's own (not a door).</summary>
        public static bool Owns(Component target) => target != null && target.name == LeftHandMarker;
    }
}
