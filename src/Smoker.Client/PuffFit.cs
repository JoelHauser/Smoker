using System;

namespace Smoker.Client
{
    /// <summary>The lighting draws fitted into the time the light-up leaves them: from the ember to the hand taking the
    /// cigarette (or the armed handoff), at the animation pace. The patterns are in real seconds and ran past that: at the
    /// default pace 4 of 15 light-ups cut the last draw's puff off, armed all of them. Pure, for tests.</summary>
    internal static class PuffFit
    {
        /// <summary>After a draw ends, before its puff goes out (s).</summary>
        public const float BreathDelay = 0.06f;

        /// <summary>The draws are never hurried past this; later ones are dropped instead.</summary>
        public const float Fastest = 0.7f;

        /// <summary>The pattern ((start, end) pairs, seconds from the ember) that fits `window`: as many of its draws as do at
        /// Fastest or slower, slowed back toward their own timing when there is room; at least the first.</summary>
        public static float[] Fit(float[] pattern, float window)
        {
            for (var n = pattern.Length; n >= 2; n -= 2)
            {
                var need = pattern[n - 1];
                var scale = Math.Min(1f, (window - BreathDelay - 0.02f) / need);
                if (scale < Fastest && n > 2)
                {
                    continue;
                }

                scale = Math.Max(scale, 0.3f);
                var fitted = new float[n];
                for (var i = 0; i < n; i++)
                {
                    fitted[i] = pattern[i] * scale;
                }

                return fitted;
            }

            return pattern;
        }
    }
}
