using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Armed smoking's left hand on the cigarette, and its way there. The grips (ArmedGrip.Fits.cs) are fitted on the
    /// left glove itself. Managed math only, for tests.
    ///
    /// EFT's frame: the arm IK is solved with the hands unsquashed; right after it, in the same LateUpdate, the hands are squashed
    /// along the view (Player.RibcageScaleCurrent; 0.79 at FOV 65) and drawn so; at the end of the frame the squash is taken off
    /// again. Clip events and the IK never see it. So a place for the hand is worked out as drawn, and un-squashed about the
    /// camera for the IK. (2026-11-29: they were mixed: the palm came out 9-16 mm off and the fingers closed beside the
    /// cigarette.)</summary>
    internal static partial class ArmedGrip
    {
        /// <summary>A direction or offset as drawn, for an unsquashed one.</summary>
        public static Vector3 Squash(Vector3 v, Vector3 axis, float k) => v + axis * ((k - 1f) * Vector3.Dot(axis, v));

        /// <summary>The unsquashed one that is drawn as v.</summary>
        public static Vector3 Unsquash(Vector3 v, Vector3 axis, float k) => v + axis * ((1f / k - 1f) * Vector3.Dot(axis, v));

        /// <summary>The palm (unsquashed, from the camera, world axes) that holds a cigarette drawn with its grip point at `grip`
        /// (from the camera) pointing along `dir`.</summary>
        public static void PalmFor(int g, Vector3 grip, Vector3 dir, Quaternion head, Vector3 axis, float k, out Vector3 pos, out Quaternion rot)
        {
            var palm = head * Palm[g];
            rot = FromTo(palm * Shaft[g], Unsquash(dir, axis, k)) * palm;
            pos = Unsquash(grip, axis, k) - rot * Point[g];
        }

        public static Vector3 GripPoint(int g) => Point[g];

        public static Vector3 ShaftIn(int g) => Shaft[g];

        // --- the way between the weapon's grip and the mouth ----------------------------------------------------------
        private const float Lift = 0.06f;                                            // off the weapon along the back of the hand
        private const float LiftEarly = 0.35f;

        /// <summary>How far to the side of the straight way the hand is at blend w (0 on the weapon, 1 at the mouth): `back`: the
        /// back of the hand on the weapon.</summary>
        public static Vector3 Detour(int g, float w, Quaternion head, Vector3 back)
        {
            w = Mathf.Clamp01(w);
            return (head * Bow[g]) * Mathf.Sin(Mathf.PI * w) + back * (Lift * Mathf.Sin(Mathf.PI * Mathf.Pow(w, LiftEarly)));
        }

        private static float Ease(float a, float b, float u)
        {
            u = Mathf.Clamp01((u - a) / (b - a));
            return u * u * (3f - 2f * u);
        }

        /// <summary>The reach at u (0..1): w, the share of the way from the weapon's grip; off, how far the hand still stands off
        /// the cigarette; hold, how far the fingers have closed on it; fingers, how far they have left the weapon's pose. To
        /// where it stands off first, then onto the cigarette open, then closed: never through it.</summary>
        public static void ReachAt(float u, out float w, out float off, out float hold, out float fingers)
        {
            w = Ease(0f, 0.62f, u);
            off = 1f - Ease(0.60f, 0.86f, u);
            hold = Ease(0.83f, 1f, u);
            fingers = Ease(0f, 0.22f, u);
        }

        /// <summary>The way back: the same the other way round (opened on it, off it, then to the weapon's grip as it is now).</summary>
        public static void HomeAt(float u, out float w, out float off, out float hold, out float fingers)
        {
            ReachAt(1f - Mathf.Clamp01(u), out w, out off, out hold, out fingers);
        }

        /// <summary>The wrist turns once the hand is off the weapon.</summary>
        public static float Turn(float w)
        {
            var u = Mathf.Clamp01((w - 0.1f) / 0.9f);
            return u * u * (3f - 2f * u);
        }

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
