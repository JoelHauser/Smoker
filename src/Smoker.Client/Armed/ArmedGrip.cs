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

        public const float ReachSeconds = 0.82f, HomeSeconds = 0.66f, ComesIn = 0.48f;

        /// <summary>The reach at u (0..1): w, the share of the way from the weapon's grip; off, how far the hand still stands off
        /// the cigarette; hold, how far the fingers have closed on it; fingers, how far they have left the weapon's pose. Toward
        /// where it stands off first, then onto the cigarette open, then closed: never through it.</summary>
        public static void ReachAt(float u, out float w, out float off, out float hold, out float fingers)
        {
            // (2026-12-25: it comes in off the way while still on it. One after the other the hand all but stopped 6 cm off; as clear of the
            // cigarette on three gloves in every grip, .work/motion/reach_cig.py)
            w = Ease(0f, 0.74f, u);
            off = 1f - Ease(ComesIn, 0.90f, u);
            hold = Ease(0.80f, 1f, u);
            fingers = Ease(0f, 0.22f, u);
        }

        /// <summary>The way back. As the reach the other way round, one step after the other, the hand was still for 0.15 s and stopped again
        /// 6 cm off (Joel 2026-12-25, of a cigar: "the hand kinda lingers"): the fingers open as it backs off, and it is on its way before it
        /// has done either. As clear of what the lips hold on three gloves, in every grip (.work/armed/home.py, .work/motion/home_cig.py).</summary>
        public static void HomeAt(float u, out float w, out float off, out float hold, out float fingers)
        {
            u = Mathf.Clamp01(u);
            hold = 1f - Ease(0f, 0.24f, u);
            off = Ease(0.03f, 0.45f, u);
            w = 1f - Ease(0.20f, 1f, u);
            fingers = 1f - Ease(0.78f, 1f, u);
        }

        /// <summary>The wrist turns once the hand is off the weapon.</summary>
        public static float Turn(float w)
        {
            var u = Mathf.Clamp01((w - 0.1f) / 0.9f);
            return u * u * (3f - 2f * u);
        }

        /// <summary>The palm's turn at share t of the way from the weapon's grip to the mouth. The shortest way between the two goes
        /// through a forearm twisted past 150 deg on 125 of 154 firearms with the cupped grip (the two are up to 180 deg apart, and
        /// which way round is shorter differs from one to the next): the wrist spun. By way of Via it unwinds as an arm does.</summary>
        public static Quaternion Turned(int g, Quaternion live, Quaternion mouth, Quaternion head, float t)
        {
            var via = Via[g];
            if (via.x * via.x + via.y * via.y + via.z * via.z + via.w * via.w < 0.5f)
            {
                return Blend(live, mouth, t);
            }

            var mid = head * via;
            return Blend(Blend(live, mid, t), Blend(mid, mouth, t), t);
        }

        /// <summary>Where a two-bone arm from `shoulder` (bone lengths upper, fore) puts its elbow to reach `wrist`, bent toward `goal` (a limb
        /// IK with a bend goal: the elbow in the plane of the shoulder-wrist line and the goal). Out of reach: the arm straight.</summary>
        public static Vector3 ElbowFor(Vector3 shoulder, Vector3 wrist, float upper, float fore, Vector3 goal)
        {
            var d = wrist - shoulder;
            var len = d.magnitude;
            if (len < 1e-5f)
            {
                return shoulder;
            }

            var n = d / len;
            len = Mathf.Min(len, (upper + fore) * 0.999f);
            var a = Mathf.Clamp((upper * upper - fore * fore + len * len) / (2f * len), -upper, upper);     // (nearer than the bones fold: straight past it)
            var h = Mathf.Sqrt(Mathf.Max(0f, upper * upper - a * a));
            var g = goal - shoulder;
            var side = g - n * Vector3.Dot(g, n);
            if (side.sqrMagnitude < 1e-10f)
            {
                side = Vector3.Cross(n, Vector3.up);
                if (side.sqrMagnitude < 1e-10f)
                {
                    side = Vector3.Cross(n, Vector3.right);
                }
            }

            return shoulder + n * a + side.normalized * h;
        }

        /// <summary>Quaternion.Slerp, managed (for tests): the shorter way.</summary>
        private static Quaternion Blend(Quaternion a, Quaternion b, float t)
        {
            var dot = a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
            var s = dot < 0f ? -1f : 1f;
            var angle = Mathf.Acos(Mathf.Min(1f, dot * s));
            float ka, kb;
            if (angle < 1e-3f)
            {
                ka = 1f - t;
                kb = t * s;
            }
            else
            {
                var sin = Mathf.Sin(angle);
                ka = Mathf.Sin((1f - t) * angle) / sin;
                kb = Mathf.Sin(t * angle) / sin * s;
            }

            var q = new Quaternion(a.x * ka + b.x * kb, a.y * ka + b.y * kb, a.z * ka + b.z * kb, a.w * ka + b.w * kb);
            var n = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return new Quaternion(q.x / n, q.y / n, q.z / n, q.w / n);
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
