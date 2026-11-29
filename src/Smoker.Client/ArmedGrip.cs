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
        // Swept over the hip pose of 154 firearms' own meshes (.work/lab/path_sweep.py): straight over, with a bow of 9 cm, the
        // V hand brushed 48 of them.
        private static readonly Vector3 Bow = new Vector3(-0.12f, -0.06f, -0.02f);   // left, down, toward the chest (head frame)
        private const float Lift = 0.06f;                                            // off the weapon along the back of the hand
        private const float LiftEarly = 0.35f;

        /// <summary>How far to the side of the straight way the hand is at blend w (0 on the weapon, 1 at the mouth): `back`: the
        /// back of the hand on the weapon.</summary>
        public static Vector3 Detour(float w, Quaternion head, Vector3 back)
        {
            w = Mathf.Clamp01(w);
            return (head * Bow) * Mathf.Sin(Mathf.PI * w) + back * (Lift * Mathf.Sin(Mathf.PI * Mathf.Pow(w, LiftEarly)));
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
