using System.Collections.Generic;

namespace Smoker.Client
{
    /// <summary>Where a cancel with the cigarette in the lips goes on from in the light-up's clip (pure: tested).</summary>
    internal static class CancelTake
    {
        /// <summary>This long after the take the hand has it for sure and the toss may start (clip seconds).</summary>
        public const float Settle = 0.12f;

        // a take has to last through the settling and the blend into the toss: a golden light-up's pack hand only brushes the
        // cigarette (6.83 to 6.90) before its real take at 8.53
        private const float Least = 0.5f;

        /// <summary>The next moment after t a hand takes the cigarette and keeps it; MaxValue when there is none. Lips: the clip's
        /// SmokerLips events, in order (time, 1 left in the lips / 0 taken).</summary>
        public static float Next(IReadOnlyList<KeyValuePair<float, int>> lips, float t)
        {
            for (var i = 0; i < lips.Count; i++)
            {
                if (lips[i].Value == 0 && lips[i].Key > t && (i + 1 >= lips.Count || lips[i + 1].Key - lips[i].Key >= Least))
                {
                    return lips[i].Key;
                }
            }

            return float.MaxValue;
        }

        /// <summary>A clip time as the share of the clip Animator.CrossFade takes.</summary>
        public static float Offset(float seconds, float length) =>
            length <= 0f || seconds <= 0f ? 0f : seconds >= length ? 1f : seconds / length;
    }
}
