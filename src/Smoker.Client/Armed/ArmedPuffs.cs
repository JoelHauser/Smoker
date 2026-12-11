namespace Smoker.Client
{
    /// <summary>Armed smoking's breathing, apart from what the left hand does: draws on the cigarette hanging from the lips every
    /// few seconds, each let out once a moment later. A hand at the lips can ask for its draw; there is only ever one at a
    /// time, and one exhale per draw. Nothing here touches the item's effects (those come once, from the use ending). Pure,
    /// for tests: `roll` gives 0..1.</summary>
    internal sealed class ArmedPuffs
    {
        public const float FirstMin = 2.5f, FirstMax = 4f;
        public const float PauseMin = 16f, PauseMax = 26f;           // from an exhale to the next draw (was 5-9.5: ~40 in a
                                                                    // five-minute smoke, Joel 2026-12-11 "drags too much")
        public const float DrawMin = 1.0f, DrawMax = 1.7f;
        public const float HoldMin = 0.45f, HoldMax = 0.9f;

        private readonly System.Func<float> _roll;
        private float _next, _drawUntil = -1f, _hold, _exhaleAt = -1f;
        private float _strength;

        public ArmedPuffs(float now, System.Func<float> roll)
        {
            _roll = roll;
            _next = now + Between(FirstMin, FirstMax);
        }

        public bool Drawing { get; private set; }

        /// <summary>When the last breath was let out (a look isn't taken right after one).</summary>
        public float LastBreathAt { get; private set; } = -100f;

        /// <summary>Drawing, or the breath still in.</summary>
        public bool Busy => Drawing || _exhaleAt >= 0f;

        private float Between(float a, float b) => a + (b - a) * _roll();

        /// <summary>A draw from the hand at the lips. False while one is still going (no second one on top of it).</summary>
        public bool Draw(float now, float seconds, float hold, float strength)
        {
            if (Busy)
            {
                return false;
            }

            Drawing = true;
            _drawUntil = now + seconds;
            _hold = hold;
            _strength = strength;
            return true;
        }

        /// <summary>The draw ends now (the cigarette leaves the lips, or goes out); what was drawn is still let out.</summary>
        public void Cut(float now)
        {
            if (Drawing)
            {
                Drawing = false;
                _exhaleAt = now + _hold;
            }
        }

        /// <summary>Every frame. `free`: the cigarette is in the lips, lit, and no hand is busy with it. Returns the strength of
        /// the breath to let out now, 0 for none; `started`: a draw from the lips alone starts this frame.</summary>
        public float Update(float now, bool free, out bool started)
        {
            started = false;
            if (Drawing && now >= _drawUntil)
            {
                Cut(now);
            }

            if (_exhaleAt >= 0f && now >= _exhaleAt)
            {
                _exhaleAt = -1f;
                LastBreathAt = now;
                _next = now + Between(PauseMin, PauseMax);
                return _strength;
            }

            if (!Busy && now >= _next)
            {
                if (free)
                {
                    started = Draw(now, Between(DrawMin, DrawMax), Between(HoldMin, HoldMax), 0.55f);
                }
                else
                {
                    _next = now + Between(0.8f, 1.6f);       // not the instant the hand is gone
                }
            }

            return 0f;
        }
    }
}
