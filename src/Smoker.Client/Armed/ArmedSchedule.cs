using System;

namespace Smoker.Client
{
    /// <summary>When the left hand comes up for an armed cigarette, and for what. Every cigarette with room for it is looked at
    /// once, early (2026-11-29 raid: first gesture after 8-13 s, then every 14-24 s, an inspection 45% of the time: one in
    /// five cigarettes of 33 s, and that one was shot at). Plain C#, for tests.</summary>
    internal sealed class ArmedSchedule
    {
        /// <summary>Seconds of the smoke a gesture needs: never one that the cigarette would end in the middle of.</summary>
        public const float Room = 6.5f;

        /// <summary>The hand has to have been free this long.</summary>
        public const float Settle = 0.6f;

        private readonly Func<float> _roll;
        private readonly float _spread;

        /// <summary>A look after the first one: no sooner than this after it, and only now and then (2026-12-04: a five-minute default smoke
        /// had ~9 of them at the 33 s pacing).</summary>
        public const float LookAgainAfter = 75f;

        /// <summary>seconds: the smoke's length. A long smoke spaces its gestures out (up to 2.2x at 132 s and over: 300 s gets about ten
        /// drags, as a real cigarette does), a short one keeps the old pacing.</summary>
        public ArmedSchedule(Func<float> roll, float seconds = 33f)
        {
            _roll = roll;
            _spread = Math.Max(1f, Math.Min(2.2f, seconds / 60f));
        }

        private float Between(float a, float b) => a + (b - a) * _roll();

        /// <summary>From the handoff: the weapon takes about 2 s to be back up.</summary>
        public float First() => Between(4.5f, 7.5f);

        public float Pause() => Between(9f, 16f) * _spread;

        /// <summary>A gesture cut short: sooner again while the cigarette hasn't been looked at.</summary>
        public float AfterInterruption(bool inspected) => inspected ? Between(8f, 13f) : Between(3.5f, 6f);

        /// <summary>sinceLook: seconds since the last inspection (infinity: none, or not tracked).</summary>
        public ArmedGesture Pick(ArmedGesture last, bool inspected, float sinceLook = float.PositiveInfinity)
        {
            if (!inspected)
            {
                return ArmedGesture.Inspect;
            }

            var r = _roll();
            if (last == ArmedGesture.Inspect)
            {
                return r < 0.5f ? ArmedGesture.DragOut : ArmedGesture.Drag;
            }

            var look = float.IsPositiveInfinity(sinceLook) ? r < 0.4f : sinceLook >= LookAgainAfter && r < 0.3f;
            return look ? ArmedGesture.Inspect : last == ArmedGesture.Drag ? ArmedGesture.DragOut : ArmedGesture.Drag;
        }
    }
}
