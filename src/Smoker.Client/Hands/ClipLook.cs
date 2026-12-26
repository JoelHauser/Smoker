using System.Collections.Generic;
using Comfort.Common;
using EFT.Animations;
using EFT.Settings;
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

        // the game's Head Bobbing setting, read again every second. SPT 5: ProceduralWeaponAnimation.FarAimPlane (4.1's way to it, called by
        // nothing in this game build) throws, and it took the rest of the frame's work with it: no burning, char, coal, ash or smoke, only the
        // cigar's bare template (Joel's picture, 2026-12-26). The setting itself is read instead.
        private static float _share;
        private static float _readAgain;
        private static bool _known, _failed;

        private static bool Share(out float share)
        {
            if (Time.unscaledTime >= _readAgain)
            {
                _readAgain = Time.unscaledTime + 1f;
                var game = Singleton<SettingsManager>.Instance?.Game?.Settings;
                if (game != null)
                {
                    (_share, _known) = (UMath.Clamp01(game.HeadBobbing.Value), true);
                }
            }

            share = _share;
            return _known;
        }

        /// <summary>A failure here costs the look down only, never what the caller does after it.</summary>
        public void Apply(Transform head, ProceduralWeaponAnimation view)
        {
            if (_failed)
            {
                return;
            }

            try
            {
                Follow(head, view);
            }
            catch (System.Exception ex)
            {
                _failed = true;
                SmokerPlugin.Logger.LogWarning($"Smoker: the view doesn't follow the smoking animations: {ex.Message}");
            }
        }

        private void Follow(Transform head, ProceduralWeaponAnimation view)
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

            if (!Share(out var share))
            {
                return;
            }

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
