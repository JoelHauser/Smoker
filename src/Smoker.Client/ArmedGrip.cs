using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Armed smoking's left hand at the lips: the mirror image of the right hand that put the cigarette there, swung
    /// with the cigarette to the corner of the mouth (wrist bends measured on the rig: 33 / 35 / 12 deg in the V / pinch /
    /// cupped grip, .work/lab/armed_mirror.py). Managed math only, for tests.</summary>
    internal static class ArmedGrip
    {
        /// <summary>The cigarette in the left palm: its place in the right one, mirrored (palm frames mirror in local z). The
        /// shaft must mirror as a direction: conjugating by the z flip alone also flips the cigarette's own z, its shaft, so
        /// the left hand held it back to front (2026-11-28 raid: the pinch's palm behind the eye).</summary>
        public static void Mirror(Vector3 rightPos, Quaternion rightRot, out Vector3 leftPos, out Quaternion leftRot)
        {
            leftPos = new Vector3(rightPos.x, rightPos.y, -rightPos.z);
            leftRot = new Quaternion(-rightRot.x, -rightRot.y, rightRot.z, rightRot.w) * new Quaternion(0f, 1f, 0f, 0f);
        }

        /// <summary>The left palm (head frame) for a cigarette at home in the corner. `cigInHead`: how the right hand left it
        /// in the lips (head frame); `rightPos`, `rightRot`: the cigarette in the right palm then.</summary>
        public static void PalmAtLips(Vector3 rightPos, Quaternion rightRot, Quaternion cigInHead, Vector3 homePos, Vector3 homeDir,
            out Vector3 palmPos, out Quaternion palmRot)
        {
            Mirror(rightPos, rightRot, out var leftPos, out var leftRot);
            // the mirrored cigarette (its own x flipped with the head's, as Mirror does: the shaft keeps its sense), turned the
            // short way to point out of the corner
            var cig = new Quaternion(cigInHead.x, -cigInHead.y, -cigInHead.z, cigInHead.w);
            var swing = FromTo(cig * Vector3.forward, homeDir);
            palmRot = swing * cig * Conj(leftRot);
            palmPos = homePos - palmRot * leftPos;
        }

        public static Quaternion Conj(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);

        /// <summary>The shortest turn taking direction a to direction b.</summary>
        public static Quaternion FromTo(Vector3 a, Vector3 b)
        {
            var d = Vector3.Dot(a, b) + Mathf.Sqrt(a.sqrMagnitude * b.sqrMagnitude);
            var c = Vector3.Cross(a, b);
            var n = Mathf.Sqrt(c.sqrMagnitude + d * d);
            return n < 1e-6f ? Quaternion.identity : new Quaternion(c.x / n, c.y / n, c.z / n, d / n);
        }
    }
}
