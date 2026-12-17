using SPTushonka.Reflection.Patching;
using System.Reflection;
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
        public static readonly Vector3 Offset = new Vector3 { x = -0.034f, y = 0f, z = -0.004f };
        public const float Yaw = -10f;

        // clip seconds: while the pack is being opened and tapped, before the cigarette is at the lips in either pack start
        private const float From = 1.2f, To = 2.6f;
        private const float LeaveSeconds = 0.8f;

        private Transform _bone;
        private Vector3 _basePos, _wrotePos;
        private Quaternion _baseRot = UMath.QuaternionIdentity, _wroteRot = UMath.QuaternionIdentity;
        private bool _moved;

        public float Weight { get; private set; }

        public static float WeightAt(float clipSeconds)
        {
            var u = UMath.Clamp01((clipSeconds - From) / (To - From));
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
                Weight = UMath.MoveTowards(Weight, 0f, dt / LeaveSeconds);
            }
            else if (clipSeconds >= 0f)
            {
                // (a cancel can send the clip back: never a jump)
                Weight = UMath.MoveTowards(Weight, WeightAt(clipSeconds), dt * 3f);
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

            if (!_moved || UMath.Neq(_bone.localPosition, _wrotePos) || _bone.localRotation != _wroteRot)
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
            var turn = q * Quaternion.AngleAxis(Yaw * Weight, UMath.Vector3Up) * Quaternion.Inverse(q);
            var mouth = UMath.Add(head.position, q * Mouth);
            _bone.SetPositionAndRotation(UMath.Add(UMath.Add(mouth, turn * (UMath.Sub(_bone.position, mouth))), q * (UMath.Mul(Offset, Weight))), turn * _bone.rotation);
            _wrotePos = _bone.localPosition;
            _wroteRot = _bone.localRotation;
        }

        public void Undo()
        {
            if (_moved && _bone != null && UMath.Eq(_bone.localPosition, _wrotePos) && _bone.localRotation == _wroteRot)
            {
                _bone.localPosition = _basePos;
                _bone.localRotation = _baseRot;
            }

            _moved = false;
            Weight = 0f;
        }

        public static readonly Vector3 Mouth = new Vector3 { x = 0f, y = -0.058f, z = 0.084f };

        /// <summary>A place in the lips (camera axes, true metres) as the armed light-up would have left it: moved about the mouth as
        /// Apply moves the whole rig at full weight. For a cigarette that went armed mid-smoke (SmokeSwitch), whose light-up stayed in the
        /// middle of the mouth.</summary>
        public static void ToSide(ref Vector3 pos, ref Quaternion rot)
        {
            var turn = Quaternion.AngleAxis(Yaw, UMath.Vector3Up);
            pos = UMath.Add(UMath.Add(Mouth, turn * (UMath.Sub(pos, Mouth))), Offset);
            rot = turn * rot;
        }

        /// <summary>ToSide undone: the middle of the mouth, where the ordinary smoke's hand takes the cigarette (SmokeSwitch, weapon down).</summary>
        public static void FromSide(ref Vector3 pos, ref Quaternion rot)
        {
            var back = Quaternion.Inverse(Quaternion.AngleAxis(Yaw, UMath.Vector3Up));
            pos = UMath.Add(Mouth, back * (UMath.Sub(UMath.Sub(pos, Offset), Mouth)));
            rot = back * rot;
        }

        public Vector3 MouthNow => UMath.Add(Mouth, UMath.Mul(Offset, Weight));
    }

    /// SPT 5: Player.IkProcess is inlined into VisualPass on 1.3.5. In 4.1's VisualPass the call right before IkProcess is the
    /// owner's PlayerBones.RotateHead, with nothing between them: its postfix is the same moment (before the IK targets are read).
    internal sealed class ArmedSidePatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(PlayerBones), nameof(PlayerBones.RotateHead));

        [PatchPostfix]
        private static void Postfix(PlayerBones __instance)
        {
            var live = SmokeEvents.Live;
            var bones = live?.Owner != null ? live.Owner.PlayerBones : null;
            if (bones != null && bones.Pointer == __instance.Pointer)
            {
                live.MoveToSide();
            }
        }
    }
}
