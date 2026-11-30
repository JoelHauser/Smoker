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

        public ArmedSchedule(Func<float> roll) => _roll = roll;

        private float Between(float a, float b) => a + (b - a) * _roll();

        /// <summary>From the handoff: the weapon takes about 2 s to be back up.</summary>
        public float First() => Between(4.5f, 7.5f);

        public float Pause() => Between(9f, 16f);

        /// <summary>A gesture cut short: sooner again while the cigarette hasn't been looked at.</summary>
        public float AfterInterruption(bool inspected) => inspected ? Between(8f, 13f) : Between(3.5f, 6f);

        public ArmedGesture Pick(ArmedGesture last, bool inspected)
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

            return r < 0.4f ? ArmedGesture.Inspect : last == ArmedGesture.Drag ? ArmedGesture.DragOut : ArmedGesture.Drag;
        }
    }
}
