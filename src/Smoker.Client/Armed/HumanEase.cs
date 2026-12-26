using System;

namespace Smoker.Client
{
    /// <summary>The human-motion pass (Joel's brief, 2026-12-01), the clips' style_classic.intent() for the armed gestures: a move into a
    /// contact (back to the lips) is quicker through the open and settles longer onto it; a move off one (away from the lips) starts
    /// carefully and is quicker once clear; the wrist's turn trails the arm a little in both and has caught up at the ends. Every curve
    /// starts and ends at rest, exactly on its poses.</summary>
    internal static class HumanEase
    {
        private const float ReachW = 0.6f, TurnLag = 0.10f;

        public static float Smooth(float u)
        {
            u = Clamp01(u);
            return u * u * (3f - 2f * u);
        }

        /// <summary>Into a contact: peak speed at 38% of the move.</summary>
        public static float Reach(float u)
        {
            u = Clamp01(u);
            return (1f - ReachW) * u * u * (3f - 2f * u) + ReachW * (6f * u * u - 8f * u * u * u + 3f * u * u * u * u);
        }

        /// <summary>Back to the lips: as Reach, without its long last settle (the hand seemed to wait there).</summary>
        public static float Settle(float u) => 0.6f * Smooth(u) + 0.4f * Reach(u);

        /// <summary>Off a contact: the mirror, peak speed at 62%.</summary>
        public static float Leave(float u) => 1f - Reach(1f - u);

        /// <summary>The wrist's share of the turn where the arm's is e at u: behind it mid-move, level at both ends.</summary>
        public static float Turn(float e, float u)
        {
            var s = (float)Math.Sin(Math.PI * Clamp01(u));
            return e * (1f - TurnLag * s * s);
        }

        private static float Clamp01(float u) => u < 0f ? 0f : u > 1f ? 1f : u;
    }
}
