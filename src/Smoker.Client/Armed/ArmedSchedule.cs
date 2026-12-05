using System;

namespace Smoker.Client
{
    /// <summary>When the left hand comes up for an armed cigarette, and for what: drags at the lips. Inspections are planned apart
    /// (InspectPlan): until 2026-12-04 every cigarette was looked at first, then one gesture in three could be a look again,
    /// ~4-5 looks in a five-minute smoke (Joel: "excessive"). Plain C#, for tests.</summary>
    internal sealed class ArmedSchedule
    {
        /// <summary>Seconds of the smoke a gesture needs: never one that the cigarette would end in the middle of.</summary>
        public const float Room = 6.5f;

        /// <summary>The hand has to have been free this long.</summary>
        public const float Settle = 0.6f;

        private readonly Func<float> _roll;
        private readonly float _spread;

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

        /// <summary>A gesture cut short: the next drag comes a little sooner than an ordinary pause.</summary>
        public float AfterInterruption(bool inspected) => Between(5f, 9f);

        /// <summary>A drag, taken out of the lips for the exhale and put back. (Until 2026-12-05 most were a drag "at the lips": the hand
        /// came up, rested on the cigarette for a second and went back, the cigarette never moving, while the lips already draw on their
        /// own (ArmedPuffs). Joel: "reaches for the cigarette and simply holds it without doing anything".) Looks and ashing come
        /// from their own plans, not from here.</summary>
        public ArmedGesture Pick(ArmedGesture last) => ArmedGesture.DragOut;
    }

    /// <summary>When an armed cigarette may be looked at (Joel 2026-12-04: roughly 1-3 in an uninterrupted five-minute smoke, varied, a real
    /// cooldown; a target, not a quota). One look at a time is ever pending: a moment it can't be taken (a blocking stance, the hand busy)
    /// puts it off, it never piles up, and none is taken just after a blocking stance is left. Its clock is the cigarette's own: a weapon
    /// or controller change doesn't reset it. Plain C#, for tests.</summary>
    internal sealed class InspectPlan
    {
        /// <summary>No look sooner than this after the last one, whatever the rate.</summary>
        public const float Cooldown = 70f;

        /// <summary>None this early in a smoke (the light-up has just shown it).</summary>
        public const float FirstAfter = 35f;

        /// <summary>A blocking stance (patrol, short brace) or a mouth puff: quiet this long after it ends.</summary>
        public const float AfterBlock = 8f, AfterPuff = 4f;

        private readonly Func<float> _roll;
        private readonly float _gap;
        private float _due, _clearAt;

        /// <summary>perFive: looks wanted in five minutes on average (0: none).</summary>
        public InspectPlan(Func<float> roll, float perFive, float now)
        {
            _roll = roll;
            _gap = perFive > 0.01f ? 300f / perFive : float.PositiveInfinity;
            _due = float.IsPositiveInfinity(_gap) ? float.PositiveInfinity : now + Math.Max(FirstAfter, _gap * Between(0.35f, 0.8f));
        }

        private float Between(float a, float b) => a + (b - a) * _roll();

        public float DueAt => _due;

        /// <summary>A look may start now (other conditions aside).</summary>
        public bool Due(float now) => now >= _due && now >= _clearAt;

        /// <summary>A look began.</summary>
        public void Taken(float now) => _due = now + Math.Max(Cooldown, _gap * Between(0.7f, 1.4f));

        /// <summary>It was due but couldn't be taken at the gesture's moment: put off, not kept waiting to fire the instant it can.</summary>
        public void PutOff(float now) => _due = Math.Max(_due, now + Between(25f, 50f));

        /// <summary>Every frame something blocks a look (a stance), and a puff's end: nothing for a while after it.</summary>
        public void Quiet(float now, float seconds) => _clearAt = Math.Max(_clearAt, now + seconds);
    }
}
