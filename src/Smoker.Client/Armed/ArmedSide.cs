using EFT;
using HarmonyLib;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Armed smoking's light-up, done at the left side of the mouth: everything the clip carries (both hands' IK markers, the
    /// elbow goals, pack, cigarette, lighter) hangs from the prefab's "weapon" bone, which is moved as one piece about the mouth.
    /// So nothing in it moves against anything else, whatever the grip, lighter or pack start, and the cigarette is left where it
    /// stays for the rest of the smoke: no hand comes back for it. The camera bone isn't under it.</summary>
    internal sealed class ArmedSide
    {
        /// <summary>34 mm left (camera axes), turned 10 deg left: the cigarette's place for the whole armed smoke, angled away from the weapon
        /// (Joel 2026-12-04: at the right angle from the start, no hand moving it after). 10 deg is the most the right arm reaches: at 14, 388 of
        /// 6454 sampled poses were out of reach, at 20 / 25 deg from 3.0 to 6.5 s of the start, the pack's close and the light-up's start
        /// (.work/pass15/side15.log, side16.py). Further would need the right hand's part re-authored for the turned rig.</summary>
        public static readonly Vector3 Offset = new Vector3(-0.034f, 0f, -0.004f);
        public const float Yaw = -10f;

        // clip seconds: while the pack is being opened and tapped, before the cigarette is at the lips in either pack start
        private const float From = 1.2f, To = 2.6f;
        private const float LeaveSeconds = 0.8f;

        private Transform _bone;
        private Vector3 _basePos, _wrotePos;
        private Quaternion _baseRot = Quaternion.identity, _wroteRot = Quaternion.identity;
        private bool _moved;

        public float Weight { get; private set; }

        public static float WeightAt(float clipSeconds)
        {
            var u = Mathf.Clamp01((clipSeconds - From) / (To - From));
            return u * u * (3f - 2f * u);
        }

        public void Begin(Transform bone)
        {
            Undo();
            _bone = bone;
            Weight = 0f;
        }

        /// <summary>The light-up's clip seconds; negative: no light-up is playing (kept). leave: it goes on as an ordinary smoke.</summary>
        public void Step(float clipSeconds, bool leave, float dt)
        {
            if (leave)
            {
                Weight = Mathf.MoveTowards(Weight, 0f, dt / LeaveSeconds);
            }
            else if (clipSeconds >= 0f)
            {
                // (a cancel can send the clip back: never a jump)
                Weight = Mathf.MoveTowards(Weight, WeightAt(clipSeconds), dt * 3f);
            }
        }

        /// <summary>Just before the arm IK reads the markers. The animator may or may not have written the bone since the last time.</summary>
        /// <summary>(head: the camera; rot: its rotation without the freelook, FreeLook.Unturned: the hands don't turn with it.)</summary>
        public void Apply(Transform head, Quaternion rot)
        {
            if (_bone == null || head == null)
            {
                return;
            }

            if (!_moved || _bone.localPosition != _wrotePos || _bone.localRotation != _wroteRot)
            {
                _basePos = _bone.localPosition;
                _baseRot = _bone.localRotation;
            }
            else
            {
                _bone.localPosition = _basePos;
                _bone.localRotation = _baseRot;
            }

            _moved = Weight > 0f;
            if (!_moved)
            {
                return;
            }

            var q = rot;
            var turn = q * Quaternion.AngleAxis(Yaw * Weight, Vector3.up) * Quaternion.Inverse(q);
            var mouth = head.position + q * Mouth;
            _bone.SetPositionAndRotation(mouth + turn * (_bone.position - mouth) + q * (Offset * Weight), turn * _bone.rotation);
            _wrotePos = _bone.localPosition;
            _wroteRot = _bone.localRotation;
        }

        public void Undo()
        {
            if (_moved && _bone != null && _bone.localPosition == _wrotePos && _bone.localRotation == _wroteRot)
            {
                _bone.localPosition = _basePos;
                _bone.localRotation = _baseRot;
            }

            _moved = false;
            Weight = 0f;
        }

        public static readonly Vector3 Mouth = new Vector3(0f, -0.058f, 0.084f);

        /// <summary>A place in the lips (camera axes, true metres) as the armed light-up would have left it: moved about the mouth as
        /// Apply moves the whole rig at full weight. For a cigarette that went armed mid-smoke (SmokeSwitch), whose light-up stayed in the
        /// middle of the mouth.</summary>
        public static void ToSide(ref Vector3 pos, ref Quaternion rot)
        {
            var turn = Quaternion.AngleAxis(Yaw, Vector3.up);
            pos = Mouth + turn * (pos - Mouth) + Offset;
            rot = turn * rot;
        }

        /// <summary>ToSide undone: the middle of the mouth, where the ordinary smoke's hand takes the cigarette (SmokeSwitch, weapon down).</summary>
        public static void FromSide(ref Vector3 pos, ref Quaternion rot)
        {
            var back = Quaternion.Inverse(Quaternion.AngleAxis(Yaw, Vector3.up));
            pos = Mouth + back * (pos - Offset - Mouth);
            rot = back * rot;
        }

        public Vector3 MouthNow => Mouth + Offset * Weight;
    }

    [HarmonyPatch(typeof(Player), nameof(Player.IkProcess))]
    internal static class ArmedSidePatch
    {
        [HarmonyPrefix]
        private static void Prefix(Player __instance)
        {
            var live = SmokeEvents.Live;
            if (live != null && ReferenceEquals(live.Owner, __instance))
            {
                live.MoveToSide();
            }
        }
    }
}
