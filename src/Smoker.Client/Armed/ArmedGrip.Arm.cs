using UnityEngine;

namespace Smoker.Client
{
    internal static partial class ArmedGrip
    {
        // --- the arm behind the hand (2026-12-26, Joel, screenshot: "the arm clips really badly and contorts") -------------------
        // The game bends the left arm toward a marker out by the handguard and hangs it from a shoulder 15 cm left of and 14 below the eye, a little
        // ahead of it. With the hand at the lips (7-20 cm from that shoulder) the marker lies almost on the line from the shoulder to the wrist, or
        // past it: the elbow whipped round that line (up to 0.46 m from one frame to the next at 30 fps) and stood up in front of the eye, the
        // sleeve over up to a third of the view, the hand folded back up to 170 deg to stay on the cigar. Measured on the game's own idle
        // poses of 140 firearms with its sleeves (.work/r13/arm/sim.py, sweep.py, shake.py).
        // So the elbow is placed by how far it is swung about that line from hanging straight down: the weapon's own swing at the weapon's
        // grip (it stays exactly where the game has it there), eased to the hold's own as the hand comes away. An angle can't cross the line.

        /// <summary>The way an elbow hangs (head frame): down, a little out and ahead. At least 32 deg off the shoulder-wrist line all the way in every hold.</summary>
        public static readonly Vector3 Hang = new Vector3(-0.1476f, -0.9841f, 0.0984f);

        /// <summary>How far the arm's root moves back out of the view while the hand is at the face (head frame, m): a shoulder ahead of the eye is right for
        /// a hand on a handguard only; 5 cm from the wrist the arm has nowhere to fold.</summary>
        public static readonly Vector3 Root = new Vector3(-0.05f, -0.05f, -0.12f);

        // deg about the shoulder-wrist line from Hang, per hold: where the wrist folds least with the sleeve out of the view (.work/r13/arm/map2.py)
        private static readonly float[] LipsSwing = { 0f, 0f, -20f, 0f, 0f };
        private static readonly float[] OutSwing = { 0f, 45f, 10f, 0f, 0f };

        /// <summary>The most the hand folds off the forearm held out for a look, for the exhale or the ash, and for a toss (straighter, the fingers' push
        /// turns with the hand toward the weapon: .work/r13/arm/launch.py).</summary>
        public const float LookFold = 30f, OutFold = 40f, TossFold = 60f;

        /// <summary>How far the arm is ours at blend w (0: the weapon's own).</summary>
        public static float ArmShare(float w) => Ease(0f, 0.8f, w);

        /// <summary>The hold's own swing alone, at the lips and held out (`away` 1).</summary>
        public static float HoldSwing(int g, float away) => LipsSwing[g] + (OutSwing[g] - LipsSwing[g]) * Mathf.Clamp01(away);

        /// <summary>The elbow's swing: the weapon's `own` at its grip, the hold's at the lips and held out (`away` 1).</summary>
        public static float Swing(int g, float own, float w, float away)
        {
            var ours = LipsSwing[g] + (OutSwing[g] - LipsSwing[g]) * Mathf.Clamp01(away);
            return own + (ours - own) * ArmShare(w);
        }

        /// <summary>v's part across the unit n, unit.</summary>
        private static Vector3 Across(Vector3 v, Vector3 n)
        {
            var side = v - n * Vector3.Dot(v, n);
            if (side.sqrMagnitude < 1e-10f)
            {
                side = Vector3.Cross(n, Vector3.right);
                if (side.sqrMagnitude < 1e-10f)
                {
                    side = Vector3.Cross(n, Vector3.up);
                }
            }

            return side / side.magnitude;
        }

        /// <summary>A turn of `deg` about the unit axis (Quaternion.AngleAxis, managed).</summary>
        private static Quaternion About(Vector3 axis, float deg)
        {
            var h = deg * Mathf.Deg2Rad * 0.5f;
            var s = Mathf.Sin(h);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(h));
        }

        private static Vector3 Line(Vector3 shoulder, Vector3 wrist)
        {
            var d = wrist - shoulder;
            var len = d.magnitude;
            return len < 1e-5f ? new Vector3(0f, 0f, 1f) : d / len;
        }

        /// <summary>How far a bend goal swings the elbow about the shoulder-wrist line from hanging (deg, -180..180).</summary>
        public static float SwingOf(Vector3 shoulder, Vector3 wrist, Vector3 goal, Vector3 hang)
        {
            var n = Line(shoulder, wrist);
            var from = Across(hang, n);
            var to = Across(goal - shoulder, n);
            return Mathf.Atan2(Vector3.Dot(n, Vector3.Cross(from, to)), Vector3.Dot(from, to)) * Mathf.Rad2Deg;
        }

        /// <summary>The bend goal that swings the elbow so far.</summary>
        public static Vector3 GoalFor(Vector3 shoulder, Vector3 wrist, Vector3 hang, float swing)
        {
            var n = Line(shoulder, wrist);
            return shoulder + About(n, swing) * Across(hang, n) * 0.4f;
        }

        /// <summary>How far the hand (knuckle: from the palm to the middle finger's, palm axes, unit) is folded off the forearm (deg).</summary>
        public static float FoldOf(Vector3 elbow, Vector3 wrist, Quaternion palm, Vector3 knuckle)
        {
            var n = Line(elbow, wrist);
            return Mathf.Acos(Mathf.Clamp(Vector3.Dot(n, palm * knuckle), -1f, 1f)) * Mathf.Rad2Deg;
        }

        /// <summary>A hand held out folds no more than `limit` off its forearm: past it the hand is turned toward the forearm (share k of it) about
        /// what it holds (`grip`, palm axes), which stays where it was; the elbow follows, so it is worked out three times over.</summary>
        public static void Straighten(Vector3 shoulder, float upper, float fore, Vector3 hang, float swing, Vector3 knuckle, Vector3 grip,
            float limit, float k, ref Vector3 wrist, ref Quaternion palm)
        {
            var from = palm;
            var held = wrist + palm * grip;
            for (var i = 0; i < 3 && k > 0f; i++)
            {
                var elbow = ElbowFor(shoulder, wrist, upper, fore, GoalFor(shoulder, wrist, hang, swing));
                var fold = FoldOf(elbow, wrist, from, knuckle);
                if (fold <= limit)
                {
                    palm = from;
                    wrist = held - palm * grip;
                    continue;
                }

                var hand = from * knuckle;
                var n = Line(elbow, wrist);
                var axis = Vector3.Cross(hand, n);
                axis = axis.sqrMagnitude < 1e-10f ? Across(hang, n) : axis / axis.magnitude;
                palm = About(axis, (fold - limit) * Mathf.Clamp01(k)) * from;
                wrist = held - palm * grip;
            }
        }
    }
}
