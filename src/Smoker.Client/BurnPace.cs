using System;

namespace Smoker.Client
{
    /// <summary>How far a cigarette has burnt, from how much of the smoke has passed and nothing else: the same share of the smoke
    /// leaves the same length whatever the duration setting. Draws run a little ahead of that and the pauses fall back behind it,
    /// never by more than Band. (2026-11-29: burnt by the time left, weighted by draws: a 14 s smoke left its lighting draws 13%
    /// burnt, a 30 s one 6-8%, and the same share of the smoke left different lengths.) Pure, for tests.</summary>
    internal static class BurnPace
    {
        /// <summary>The most a cigarette is ahead of or behind the smoke, in paper (1 = all of it; 0.03 = 1.5 mm).</summary>
        public const float Band = 0.03f;

        private const float DrawWeight = 9f, DrawShare = 0.2f;

        /// <summary>`lit`: seconds burning, this frame's dt included; `left`: seconds until it must be a butt.</summary>
        public static float Next(float burnt, float max, float dt, bool drawing, float lit, float left)
        {
            if (left <= 0f || dt <= 0f)
            {
                return burnt;
            }

            var total = lit + left;
            var p = Math.Min(1f, lit / total);
            var even = max * p;
            // no lead or lag at either end: every cigarette starts whole and ends the same butt
            var band = Band * Math.Min(1f, Math.Min(p, 1f - p) / 0.1f);
            var rate = max / total * (drawing ? DrawWeight : 1f) / (1f + (DrawWeight - 1f) * DrawShare);
            var next = Math.Max(even - band, Math.Min(even + band, burnt + rate * dt));
            return Math.Max(burnt, Math.Min(max, next));          // (what is burnt stays burnt)
        }
    }
}
