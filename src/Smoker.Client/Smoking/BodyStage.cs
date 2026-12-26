using System;
using System.Reflection;
using EFT;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Your own smoke seen from outside (a free camera): the hands' clips are made for the first-person camera, which stands still
    /// there, so what they carry hung in front of the chest. Instead the whole hands prefab is moved each frame so that the clips' mouth is the
    /// body's, and the arms follow it by the game's own IK.
    ///
    /// DebugTools' free camera makes the body's point of view FreeCamera, not ThirdPerson: "not first person" is the test. Nothing here runs in
    /// first person. Whatever is written is written again by the game every frame, so going back needs next to nothing undone.</summary>
    internal static class BodyStage
    {
        /// <summary>The lips' line from the head bone, in the face's axes (right, up, ahead; m): a marker there lies on the lips of all 22 head
        /// models (.work/tp/marks.png).</summary>
        internal static readonly Vector3 Lips = new Vector3 { x = 0f, y = -0.014f, z = 0.140f };

        // the head bone's axes to the face's: up is its -x, ahead its +y
        private static readonly Quaternion FaceInHead = new Quaternion(0.5f, -0.5f, -0.5f, -0.5f);

        // the game's camera from the clips' camera bone (tools/clips/preview.py: CAMERA_OFFSET made square, CAMERA_SHIFT)
        private static readonly Quaternion CameraInBone = new Quaternion(0.78526373f, 0.05726669f, 0.02945648f, 0.61580332f);
        private static readonly Vector3 CameraShift = new Vector3 { x = 0.004f, y = -0.0091f, z = 0.0026f };

        private static bool _failed;
        private static Transform _eyes;

        /// <summary>Whether this player is seen from outside now (and that view works).</summary>
        public static bool Third(Player player) => player != null && !_failed && !player.FirstPersonPointOfView;

        /// <summary>Something here broke: said once, and from then on as it was without it.</summary>
        public static void Fail(string what, Exception ex)
        {
            if (!_failed)
            {
                _failed = true;
                SmokerPlugin.Logger.LogWarning($"Smoker: third person: {what} failed, smoking is shown as before: {ex}");
            }
        }

        /// <summary>Where the first-person camera would be for this body: its mouth (ArmedSide.Mouth) on the body's lips. Placed again at every
        /// call. Null without a head bone.</summary>
        public static Transform Eyes(Player player)
        {
            var head = player != null && player.PlayerBones != null && player.PlayerBones.Head != null ? player.PlayerBones.Head.Original : null;
            if (head == null)
            {
                return null;
            }

            if (_eyes == null)
            {
                _eyes = new GameObject("SmokerEyes").transform;
                UnityEngine.Object.DontDestroyOnLoad(_eyes.gameObject);
            }

            var face = head.rotation * FaceInHead;
            _eyes.SetPositionAndRotation(UMath.Add(head.position, face * (UMath.Sub(Lips, ArmedSide.Mouth))), face);
            return _eyes;
        }

        /// <summary>The lips, world. False without a head bone.</summary>
        public static bool Mouth(Player player, out Vector3 at, out Quaternion face)
        {
            at = UMath.Vector3Zero;
            face = UMath.QuaternionIdentity;
            var head = player != null && player.PlayerBones != null && player.PlayerBones.Head != null ? player.PlayerBones.Head.Original : null;
            if (head == null)
            {
                return false;
            }

            face = head.rotation * FaceInHead;
            at = UMath.Add(head.position, face * Lips);
            return true;
        }

        public static void Unload()
        {
            if (_eyes != null)
            {
                UnityEngine.Object.Destroy(_eyes.gameObject);
                _eyes = null;
            }
        }

        // --- the maths (managed, for tests) ----------------------------------------------------------------------------
        /// <summary>The clips' camera axes and mouth in the hands prefab's root frame, unsquashed, from Camera_animated's pose there. The clips are
        /// made at the game's squash for FOV 65 (TrueLength.AuthoredSquash); from outside there is none.</summary>
        internal static void ClipMouth(Vector3 bonePos, Quaternion boneRot, out Quaternion axes, out Vector3 mouth)
        {
            axes = boneRot * CameraInBone;
            const float k = TrueLength.AuthoredSquash;
            var eye = UMath.Add(new Vector3 { x = bonePos.x, y = bonePos.y, z = bonePos.z * k }, boneRot * CameraShift);
            mouth = UMath.Add(eye, axes * ArmedSide.Mouth);
            mouth.z /= k;
        }

        /// <summary>The point of the smoked thing the lips close on (root frame): LipDepth from its end, as TrueLength draws it without a squash.</summary>
        internal static Vector3 HeldAt(Vector3 carrier, Quaternion carrierRot, float lips, float gripZ, float length, float lipDepth)
        {
            var d = carrierRot * UMath.Vector3Forward;
            var authored = 1f / UMath.Magnitude(new Vector3 { x = d.x, y = d.y, z = d.z * TrueLength.AuthoredSquash });
            return UMath.Add(carrier, UMath.Mul(d, (TrueLength.Offset(1f, authored, lips, gripZ, length) + lipDepth)));
        }

        /// <summary>How far the thing is at the mouth (then it, not the clips' mouth, is put on the lips: without the squash they are up to 3 cm
        /// apart) and how far away from it, for the distance between the two.</summary>
        internal static void Near(float gap, out float at, out float away)
        {
            at = Smooth((0.12f - gap) / 0.08f);
            away = Smooth((gap - 0.10f) / 0.25f);
        }

        /// <summary>Away from the mouth everything is held this much lower: the clips bring it up before the eyes, which nod down to it; the
        /// body's head does not, and the box and both hands were at face height.</summary>
        internal const float Lower = 0.10f;

        /// <summary>The point (root frame) that goes on the body's lips.</summary>
        internal static Vector3 Anchor(Vector3 mouth, Vector3 held, Quaternion axes, float at, float away) =>
            UMath.Add(UMath.Add(mouth, UMath.Mul((UMath.Sub(held, mouth)), at)), axes * new Vector3 { x = 0f, y = Lower * away, z = 0f });

        internal static float Smooth(float u)
        {
            u = UMath.Clamp01(u);
            return u * u * (3f - 2f * u);
        }

        // Weapon up, first person keeps it well to the side of the eye and turned off the sights. On the body it sits in the left corner of the
        // mouth, half as far turned.
        private const float CornerRight = -0.012f, CornerAhead = -0.004f, TurnKept = 0.5f, CornerFrom = 20f;

        /// <summary>How the armed smoke's frame (the first-person camera's) lies from the body's Eyes for its place in the lips (`pos`, `rot`: camera
        /// axes) to be the corner of the real mouth: `shift` in their axes, `yaw` about up. One move for the thing, the hand that comes for it and
        /// the gestures, so they stay together.</summary>
        internal static void Corner(Vector3 pos, Quaternion rot, float lipDepth, out Vector3 shift, out float yaw)
        {
            var dir = rot * UMath.Vector3Forward;
            var turned = UMath.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            yaw = -turned * (1f - TurnKept);
            var side = UMath.Clamp01(-turned / CornerFrom);
            var h = yaw * Mathf.Deg2Rad * 0.5f;
            var q = new Quaternion(0f, UMath.Sin(h), 0f, UMath.Cos(h));
            shift = UMath.Sub(UMath.Add(ArmedSide.Mouth, UMath.Mul(new Vector3 { x = CornerRight, y = 0f, z = CornerAhead }, side)), q * (UMath.Add(pos, UMath.Mul(dir, lipDepth))));
        }

        // Other players' hand brings it to the mouth by the game's own eating animation, which knows no cigar: at most this is made up.
        private const float MaxSlide = 0.025f, MaxTurn = 35f;

        /// <summary>The thing in another player's fingers, near the mouth: turned about where they hold it, and slid through them, so that its end
        /// meets the lips. Never off the fingers. `grip`: the held point; `dir`: along it, to the lit end; `lipZ`: from the grip back to where the
        /// lips close.</summary>
        internal static void ToLips(Vector3 grip, Vector3 dir, Vector3 lips, float lipZ, out Quaternion turn, out float slide)
        {
            turn = UMath.QuaternionIdentity;
            slide = 0f;
            var to = UMath.Sub(grip, lips);
            var far = UMath.Magnitude(to);
            var w = Smooth((0.10f - UMath.Magnitude((UMath.Sub(UMath.Sub(grip, UMath.Mul(dir, lipZ)), lips)))) / 0.06f);
            if (w <= 0f || far < 0.02f)
            {
                return;
            }

            var want = UMath.Div(to, far);
            var angle = UMath.Acos(UMath.Clamp(UMath.Dot(dir, want), -1f, 1f)) * Mathf.Rad2Deg;
            if (angle > 0.01f)
            {
                var axis = UMath.Cross(dir, want);
                var n = UMath.Magnitude(axis);
                if (n > 1e-5f)
                {
                    var h = UMath.Min(angle, MaxTurn) * w * Mathf.Deg2Rad * 0.5f;
                    axis = UMath.Mul(axis, UMath.Sin(h) / n);
                    turn = new Quaternion(axis.x, axis.y, axis.z, UMath.Cos(h));
                }
            }

            slide = UMath.Clamp(lipZ - far, -MaxSlide, MaxSlide) * w;
        }
    }

    /// <summary>One smoke's hands prefab on the body (BodyStage), weapon down: moved just before the arm IK reads its markers.</summary>
    internal sealed class BodyCarry
    {
        private const float ComeSeconds = 0.3f, BlendRate = 6f;

        private Transform _root, _camera;
        private float _weight, _at, _away;
        private int _frame = -1;

        public bool On { get; private set; }

        public void Reset()
        {
            On = false;
            _weight = 0f;
            _root = _camera = null;
            _frame = -1;
        }

        /// <summary>`stage`: the clips' object under the hands prefab; `held`: the smoked thing, on its carrier.</summary>
        public void Apply(Player player, Player.MedsController controller, Transform stage, Transform held, float lips, SmokableProfile kind)
        {
            var bones = player.PlayerBones;
            var hands = controller != null ? controller.ControllerGameObject : null;
            if (hands == null || held == null || held.parent == null || bones == null || !Il2CppHelpers.Same(player.HandsController, controller) ||
                !BodyStage.Mouth(player, out var mouthAt, out var face))
            {
                return;
            }

            if (_root != hands.transform)
            {
                _root = hands.transform;
                _camera = Hierarchy.Find(stage, "Camera_animated");
            }

            if (_camera == null)
            {
                return;
            }

            // (the game sways the weapon's root and hangs it from the body's animation; the clips have it at rest)
            var weapon = bones.Weapon_Root_Anim;
            if (weapon != null && weapon.IsChildOf(stage))
            {
                weapon.localPosition = UMath.Vector3Zero;
                weapon.localRotation = UMath.QuaternionIdentity;
            }

            var back = Quaternion.Inverse(stage.rotation);
            BodyStage.ClipMouth(back * (UMath.Sub(_camera.position, stage.position)), back * _camera.rotation, out var axes, out var mouth);
            var carrier = held.parent;
            var end = BodyStage.HeldAt(back * (UMath.Sub(carrier.position, stage.position)), back * carrier.rotation, lips, kind.GripZ, kind.Length, kind.LipDepth);
            BodyStage.Near(UMath.Magnitude((UMath.Sub(end, mouth))), out var at, out var away);

            // (eased: a prop put away or thrown jumps to its next place)
            var fresh = !On || Time.frameCount - _frame > 2;
            var step = Time.deltaTime * BlendRate;
            _at = fresh ? at : UMath.MoveTowards(_at, at, step);
            _away = fresh ? away : UMath.MoveTowards(_away, away, step);
            _weight = UMath.MoveTowards(_weight, 1f, Time.deltaTime / ComeSeconds);
            _frame = Time.frameCount;
            On = true;

            // at the mouth with the face; away from it with the body's aim: a look aside doesn't swing the box round
            var turn = Quaternion.Slerp(face, player.HandsRotation, _away) * Quaternion.Inverse(axes);
            var place = UMath.Sub(mouthAt, turn * BodyStage.Anchor(mouth, end, axes, _at, _away));
            var stageTurn = Quaternion.Inverse(_root.rotation) * stage.rotation;
            var stageAt = Quaternion.Inverse(_root.rotation) * (UMath.Sub(stage.position, _root.position));
            var rootTurn = turn * Quaternion.Inverse(stageTurn);
            _root.SetPositionAndRotation(UMath.Sub(place, rootTurn * stageAt), rootTurn);

            Weigh(player);
        }

        /// <summary>The arms on the clips' hands, whatever the body's own animation gives them; but a door it opens has the left one.</summary>
        private void Weigh(Player player)
        {
            var limbs = player._limbs;
            if (limbs == null || limbs.Length < 2 || limbs[0] == null || limbs[1] == null)
            {
                return;
            }

            var right = UMath.Max(player._firstPersonRightHand, _weight);
            player._firstPersonRightHand = right;
            limbs[1].solver.IKPositionWeight = right;
            limbs[1].solver.IKRotationWeight = right;
            var animator = player.MovementContext != null ? player.MovementContext.PlayerAnimator : null;
            if (animator != null && animator.AnimatedInteractions != null && animator.AnimatedInteractions.IsInteractionPlaying)
            {
                return;
            }

            var left = UMath.Max(player._firstPersonLeftHand, _weight);
            player._firstPersonLeftHand = left;
            limbs[0].solver.IKPositionWeight = left;
            limbs[0].solver.IKRotationWeight = left;
            if (player.HandPosers != null && player.HandPosers.Length > 0 && player.HandPosers[0] != null)
            {
                player.HandPosers[0].weight = left;
            }
        }

        /// <summary>The elbows toward the clips' own goals.</summary>
        public void Bend(Player player)
        {
            if (!On || _frame != Time.frameCount || player._elbowBends == null || player.PlayerBones.BendGoals == null)
            {
                return;
            }

            Weigh(player);
            for (var i = 0; i < 2 && i < player._elbowBends.Length && i < player.PlayerBones.BendGoals.Length; i++)
            {
                var goal = player.PlayerBones.BendGoals[i];
                if (goal != null && player._elbowBends[i] != null)
                {
                    goal.position = UMath.Lerp(goal.position, player._elbowBends[i].position, _weight);
                }
            }
        }

        /// <summary>First person again: the prefab where the game has it (it puts it there itself every frame it turns the body).</summary>
        public void Leave(Player player)
        {
            if (On && _root != null && player != null && player.PlayerBones != null && player.PlayerBones.Ribcage != null &&
                player.HandsController != null && player.HandsController.ControllerGameObject == _root.gameObject)
            {
                _root.SetPositionAndRotation(player.PlayerBones.Ribcage.Original.position, player.HandsRotation);
            }

            Reset();
        }
    }

    /// <summary>SPT 5: Player.IkProcess is inlined on 1.3.5; PlayerBones.RotateHead is the call before it (ArmedSidePatch). The game sets the
    /// arms' weights from _firstPersonRightHand/_firstPersonLeftHand right after, and the arm batch reads the markers, which are on the prefab.</summary>
    internal sealed class BodyCarryPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(PlayerBones), nameof(PlayerBones.RotateHead));

        [PatchPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(PlayerBones __instance)
        {
            var live = SmokeEvents.Live;
            var bones = live != null && live.Owner != null ? live.Owner.PlayerBones : null;
            if (bones != null && bones.Pointer == __instance.Pointer)
            {
                live.CarryToBody();
            }
        }
    }

    internal sealed class BodyElbowsPatch : SmokerPatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(Player), nameof(Player.AdjustElbows));

        [PatchPostfix]
        private static void Postfix(Player __instance)
        {
            var live = SmokeEvents.Live;
            if (live != null && Il2CppHelpers.Same(live.Owner, __instance))
            {
                live.BendToBody();
            }
        }
    }
}
