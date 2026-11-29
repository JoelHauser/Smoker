using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The armed discards: compact left-hand versions of the three ordinary ones. Each is a wind-up and a throw of the
    /// palm away from its place at the lips (head frame; to the left or ahead, never toward the weapon), the wrist turning
    /// about one axis. The cigarette leaves with the hand's own motion at the release plus the fingers' push. Managed math
    /// only, for tests.</summary>
    internal sealed class ArmedToss
    {
        public readonly string Name;
        public readonly float Seconds;
        private readonly float _wind;                     // share of the time spent winding up
        private readonly Vector3 _back, _release, _axis;
        private readonly float _cock, _turn;              // deg about _axis: wound up, at the release
        private readonly Vector3 _push, _spin;            // the fingers' own (head frame): m/s, deg/s

        private ArmedToss(string name, float seconds, float wind, Vector3 back, Vector3 release, Vector3 axis, float cock, float turn,
            Vector3 push, Vector3 spin)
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
            new ArmedToss("flick", 0.40f, 0.45f, new Vector3(-0.07f, -0.045f, 0.06f), new Vector3(-0.10f, -0.035f, 0.15f),
                new Vector3(1f, 0f, 0f), 14f, -32f, new Vector3(-0.25f, 0.45f, 1.5f), new Vector3(-500f, 0f, 0f)),
            // slower and low: the hand rolls over and lets it tumble off the fingers
            new ArmedToss("roll", 0.58f, 0.55f, new Vector3(-0.06f, -0.07f, 0.05f), new Vector3(-0.11f, -0.085f, 0.12f),
                new Vector3(0f, 0f, 1f), -12f, 34f, new Vector3(-0.20f, 0.45f, 0.75f), new Vector3(-250f, 0f, 120f)),
            // a wide one out to the left
            new ArmedToss("side", 0.48f, 0.5f, new Vector3(-0.035f, -0.05f, 0.08f), new Vector3(-0.19f, -0.04f, 0.10f),
                new Vector3(0f, 1f, 0f), 16f, -36f, new Vector3(-1.4f, 0.4f, 0.4f), new Vector3(0f, -300f, 0f)),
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
        public Vector3 LaunchVelocity(Vector3 arm) => PalmVelocity + Vector3.Cross(TurnRate * Mathf.Deg2Rad, arm) + _push;

        public Vector3 LaunchSpin => TurnRate + _spin;

        /// <summary>After the release the hand runs on from its speed and stops within `through` metres.</summary>
        public void After(float seconds, float through, out Vector3 offset, out Quaternion turn)
        {
            var v = PalmVelocity;
            var speed = v.magnitude;
            offset = _release + v * ((1f - Mathf.Exp(-seconds * speed / through)) * through / speed);
            turn = About(_turn);
        }

        private Quaternion About(float deg)
        {
            var h = deg * Mathf.Deg2Rad * 0.5f;
            var s = Mathf.Sin(h);
            return new Quaternion(_axis.x * s, _axis.y * s, _axis.z * s, Mathf.Cos(h));
        }
    }
}
