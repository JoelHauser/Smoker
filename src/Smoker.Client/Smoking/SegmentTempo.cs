using System;

namespace Smoker.Client
{
    /// <summary>The human-motion pass (Joel's brief, 2026-12-01): each drag and idle of the smoking clip plays at its own tempo,
    /// a little quicker or slower, picked once when the segment is chosen and held for the whole of it (never changed mid-move,
    /// never noise). The clip's events ride the clip, so the exhale, the ash tap and the segment boundary stay on their motion.
    /// The light-up, the regrips, the hold and the discard play at the pace itself.</summary>
    internal static class SegmentTempo
    {
        public const float Min = 0.95f;
        public const float Max = 1.05f;

        /// <summary>The tempo for a segment: roll in [0, 1); only drags and idles vary. Not the same side of 1 three times
        /// running (last: the two before, 0 for none).</summary>
        public static float Pick(float roll, bool varies, float last1 = 0f, float last2 = 0f)
        {
            if (!varies)
            {
                return 1f;
            }

            var t = Min + (Max - Min) * Math.Min(Math.Max(roll, 0f), 1f);
            if (last1 != 0f && last2 != 0f && Math.Sign(last1 - 1f) == Math.Sign(last2 - 1f) && Math.Sign(t - 1f) == Math.Sign(last1 - 1f))
            {
                t = 2f - t;                 // mirrored about 1: the other side, as far from it
            }

            return t;
        }
    }
}
