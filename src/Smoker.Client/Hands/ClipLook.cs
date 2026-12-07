using System.Collections.Generic;
using EFT.Animations;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The view following the clip's camera bone in full. The game applies only a share of an animation's camera
    /// turn (its Head Bobbing setting, as ProceduralWeaponAnimation.FarAimPlane); with "Look down while smoking" on, the
    /// rest is added on the head each frame, so the light-up's glance down and the drags' tilt read as authored.</summary>
    internal sealed class ClipLook
    {
        // the camera bone's rest (the clips' frame of reference): turned over about X
        private static readonly Quaternion Rest = new Quaternion(-1f, 0f, 0f, 0f);
        private static bool _logged;
        private Quaternion _written;

        public void Apply(Transform head, ProceduralWeaponAnimation view)
        {
            var container = view != null ? view.HandsContainer : null;
            if (!SmokerPlugin.LookDown.Value || head == null || container == null || container.CameraAnimatedFP == null ||
                container.CameraAnimatedTP == null)
            {
                return;
            }

            // already done this frame (the head keeps what we wrote until the game writes it again)
            var current = head.localRotation;
            if (current == _written)
            {
                return;
            }

            var share = UMath.Clamp01(view.FarAimPlane);
            var authored = container.CameraAnimatedFP.localRotation * container.CameraAnimatedTP.localRotation;
            var shown = Quaternion.Lerp(Rest, authored, share);
            _written = authored * Quaternion.Inverse(shown) * current;
            head.localRotation = _written;
            if (!_logged && Quaternion.Angle(authored, shown) > 5f)
            {
                _logged = true;
                SmokerPlugin.Logger.LogInfo($"Smoker: added {Quaternion.Angle(authored, shown):0}deg of the clip's camera turn that the game " +
                                         $"left out (Head Bobbing {share:0.00})");
            }
        }
    }

    /// <summary>Bones' local poses taken once and put back later: the snack prefab's pack bones, which our clips move
    /// to carry the props, as the game left them for the next real snack.</summary>
    internal sealed class BoneSnapshot
    {
        private readonly List<(Transform Bone, Vector3 Position, Quaternion Rotation, Vector3 Scale)> _poses =
            new List<(Transform, Vector3, Quaternion, Vector3)>();

        public bool Taken => _poses.Count > 0;

        /// <summary>Takes the bones' poses, the first time only (a pooled prefab is dressed many times).</summary>
        public void Take(IEnumerable<Transform> bones)
        {
            if (Taken)
            {
                return;
            }

            foreach (var bone in bones)
            {
                if (bone != null)
                {
                    _poses.Add((bone, bone.localPosition, bone.localRotation, bone.localScale));
                }
            }
        }

        public void Restore()
        {
            foreach (var (bone, position, rotation, scale) in _poses)
            {
                if (bone != null)
                {
                    bone.localPosition = position;
                    bone.localRotation = rotation;
                    bone.localScale = scale;
                }
            }
        }
    }
}
