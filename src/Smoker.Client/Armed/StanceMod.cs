using System;
using System.Reflection;
using BepInEx.Bootstrap;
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
        private static Func<object, string> _stance;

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
                if (!Chainloader.PluginInfos.TryGetValue(Guid, out var info) || info.Instance == null)
                {
                    return;
                }

                var plugin = info.Instance.GetType();
                _instance = AccessTools.Field(plugin, "StanceControllerInstance");
                var getter = _instance != null ? AccessTools.PropertyGetter(_instance.FieldType, "CurrentStanceType") : null;
                if (_instance == null || !_instance.IsStatic || getter == null || !getter.ReturnType.IsEnum)
                {
                    SmokerPlugin.Log.LogInfo($"Smoker: Stance Overhaul {info.Metadata.Version} isn't the version known: armed gestures go by the game's own state only");
                    return;
                }

                var names = Enum.GetNames(getter.ReturnType);
                var values = new object[names.Length];           // (boxed once: this is asked every frame)
                Enum.GetValues(getter.ReturnType).CopyTo(values, 0);
                _stance = o =>
                {
                    var now = getter.Invoke(o, null);
                    for (var i = 0; i < names.Length; i++)
                    {
                        if (values[i].Equals(now))
                        {
                            return names[i];
                        }
                    }

                    return "None";
                };
                SmokerPlugin.Log.LogInfo($"Smoker: Stance Overhaul {info.Metadata.Version} found: armed gestures follow its stances");
            }
            catch (Exception ex)
            {
                _failed = true;
                SmokerPlugin.Log.LogInfo($"Smoker: Stance Overhaul can't be read ({ex.Message}): armed gestures go by the game's own state only");
            }
        }

        private static int _frame = -1;
        private static string _now = "None";

        /// <summary>The stance in force ("None" without the mod, or standing normally), looked up once a frame.</summary>
        public static string Current
        {
            get
            {
                if (!Present)
                {
                    return "None";
                }

                if (_frame != Time.frameCount)
                {
                    _frame = Time.frameCount;
                    try
                    {
                        var o = _instance.GetValue(null);
                        _now = o != null ? _stance(o) : "None";
                    }
                    catch (Exception ex)
                    {
                        _failed = true;
                        _now = "None";
                        SmokerPlugin.Log.LogInfo($"Smoker: Stance Overhaul stopped answering ({ex.Message})");
                    }
                }

                return _now;
            }
        }

        /// <summary>Whether a drag or an inspection can be done cleanly with the weapon held so. The final toss isn't held back by
        /// it: a burnt-out butt doesn't wait for the player to change stance.</summary>
        /// <summary>Whether the left hand may take it out for a look in this stance (Joel 2026-12-04: none in the patrol stance or the
        /// short brace; 0.1.1 has no stance by that name: its "Short-Stocking" is ShortStock, which already shows no gesture). Drags and
        /// the puffs in the lips go on.</summary>
        public static bool AllowsInspection(string stance) => stance != "PatrolStance" && stance != "ShortStock" && ShowsCigarette(stance);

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
