using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The armed discards: compact left-hand ones, made out in front of the mouth where the hand holds the cigarette after a drag
    /// (ArmedSmoke.TossPose; 2026-12-03: they were made right at the lips). Each gathers and throws the palm a few
    /// centimetres (head frame; to the left or ahead, never toward the weapon), the wrist turning about one axis. The
    /// cigarette leaves with the hand's own motion at the release plus the fingers' push. Managed math only, for tests.</summary>
    internal sealed class ArmedToss
    {
        public readonly string Name;
        public readonly float Seconds;
        private readonly float _wind;                     // share of the time spent winding up
        private readonly Vector3 _back, _release, _axis;
        private readonly float _cock, _turn;              // deg about _axis: wound up, at the release
        private readonly Vector3[] _push;                 // the fingers' own (head frame), per hold (V, pinch, cupped, robusto, panetela): m/s. Fitted so that the
                                                          // cigarette never goes into the hand it leaves (2026-12-03: 2-3 mm in eight of nine)
        private readonly Vector3 _spin;                   // deg/s

        private ArmedToss(string name, float seconds, float wind, Vector3 back, Vector3 release, Vector3 axis, float cock, float turn,
            Vector3[] push, Vector3 spin)
        {
            Name = name;
            Seconds = seconds;
            _wind = wind;
            _back = back;
            _release = release;
            _axis = axis;
            _cock = cock;
            _turn = turn;
            _push = push;
            _spin = spin;
        }

        // the order of the ordinary discards (DiscardVariant): flick, roll, side
        public static readonly ArmedToss[] All =
        {
            // a crisp flick ahead, the wrist snapping up
            new ArmedToss("flick", 0.36f, 0.5f, new Vector3(0f, -0.016f, -0.016f), new Vector3(-0.020f, 0.012f, 0.044f),
                new Vector3(1f, 0f, 0f), 12f, -16f, new[] { new Vector3(-0.98f, 1.37f, 1.26f), new Vector3(0.53f, 0.53f, 1.30f), new Vector3(0.79f, 0.53f, 1.16f), new Vector3(0.65f, 2.59f, 1.32f), new Vector3(0.42f, 2.14f, 1.47f) }, new Vector3(-200f, 0f, 0f)),
            // slower: the forearm rolls over and lets it tumble off the fingers
            new ArmedToss("roll", 0.50f, 0.52f, new Vector3(0f, -0.018f, -0.010f), new Vector3(-0.022f, 0.004f, 0.030f),
                new Vector3(0f, 0f, 1f), -12f, 22f, new[] { new Vector3(0.89f, 1.20f, 0.13f), new Vector3(0.65f, 1.20f, 0.63f), new Vector3(0.34f, 1.20f, 0.83f), new Vector3(0.67f, 1.66f, 0.64f), new Vector3(0.70f, 1.58f, 0.64f) }, new Vector3(0f, 0f, 150f)),
            // out to the left
            new ArmedToss("side", 0.43f, 0.5f, new Vector3(0f, -0.010f, -0.014f), new Vector3(-0.070f, 0.010f, 0.016f),
                new Vector3(0f, 1f, 0f), 12f, -20f, new[] { new Vector3(0.47f, 1.42f, -0.03f), new Vector3(-0.50f, 0.98f, 1.02f), new Vector3(-0.03f, 1.20f, 0.90f), new Vector3(0.14f, 1.90f, 1.16f), new Vector3(-0.35f, 1.90f, 0.94f) }, new Vector3(0f, -150f, 0f)),
        };

        /// <summary>The palm's offset from its place at the lips and the wrist's turn (head frame), at u (0..1) of the gesture:
        /// winds up and stops, then accelerates into the release.</summary>
        public void At(float u, out Vector3 offset, out Quaternion turn)
        {
            float deg;
            if (u < _wind)
            {
                var k = Mathf.Clamp01(u / _wind);
                k = k * k * (3f - 2f * k);
                offset = _back * k;
                deg = _cock * k;
            }
            else
            {
                var k = Mathf.Clamp01((u - _wind) / (1f - _wind));
                k *= k;
                offset = _back + (_release - _back) * k;
                deg = _cock + (_turn - _cock) * k;
            }

            turn = About(deg);
        }

        private float ReleaseRate => 2f / (Seconds * (1f - _wind));

        /// <summary>The palm's velocity at the release (head frame, m/s).</summary>
        public Vector3 PalmVelocity => (_release - _back) * ReleaseRate;

        /// <summary>The wrist's turn at the release (head frame, deg/s).</summary>
        public Vector3 TurnRate => _axis * ((_turn - _cock) * ReleaseRate);

        /// <summary>How the cigarette, `arm` (head frame, m) from the palm, leaves: the palm's speed, what the wrist's turn adds
        /// out there, and the fingers' push.</summary>
        public Vector3 LaunchVelocity(Vector3 arm, int grip) => PalmVelocity + Vector3.Cross(TurnRate * Mathf.Deg2Rad, arm) + _push[grip];

        /// <summary>The same with the hand turned by `eased` from the pose the push was fitted in (ArmedGrip.Straighten): the fingers push their own way.</summary>
        public Vector3 LaunchVelocity(Vector3 arm, int grip, Quaternion eased) => LaunchVelocity(arm, grip) + (eased * _push[grip] - _push[grip]);

        public Vector3 LaunchSpin => TurnRate + _spin;

        /// <summary>After the release the hand runs on from its speed and stops within `through` metres.</summary>
        public void After(float seconds, float through, out Vector3 offset, out Quaternion turn)
        {
            var v = PalmVelocity;
            var speed = v.magnitude;
            var run = (1f - Mathf.Exp(-seconds * speed / through)) * through / speed;
            offset = _release + v * run;
            turn = About(_turn + (_turn - _cock) * ReleaseRate * run);      // (the wrist too: it stopped dead from 350-430 deg/s)
        }

        private Quaternion About(float deg)
        {
            var h = deg * Mathf.Deg2Rad * 0.5f;
            var s = Mathf.Sin(h);
            return new Quaternion(_axis.x * s, _axis.y * s, _axis.z * s, Mathf.Cos(h));
        }
    }
}
