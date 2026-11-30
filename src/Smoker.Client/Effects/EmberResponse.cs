using System;

namespace Smoker.Client
{
    /// <summary>How the coal answers a drag, in plain C# (tests run it). Two first-order stages: Heat follows the air being
    /// drawn through (quick to build, slow to bleed off), Glow follows Heat a little later. The pair gives an S-shaped
    /// brightening when a drag starts and a long, smooth settling after it, with no kink at either end. The old linear
    /// ramp (5.5/s up, 0.9/s down) went from dark to full in 0.18 s with a corner at both ends: it read as a switch.</summary>
    internal struct EmberResponse
    {
        public const float BuildTau = 0.14f;     // seconds: ~90% of a drag's heat in ~0.45 s with the second stage
        public const float CoolTau = 1.0f;       // seconds: mostly settled ~2.5 s after the drag
        public const float LightingCoolTau = 0.28f;
        public const float GlowTau = 0.09f;      // the second stage: rounds the corners

        public float Heat, Glow;

        public void Reset()
        {
            Heat = 0f;
            Glow = 0f;
        }

        /// <summary>cool: how fast it dies back (the short lighting draws use a quicker one, so each flares on its own).</summary>
        public void Step(bool drawing, float dt, float cool = CoolTau)
        {
            if (dt <= 0f)
            {
                return;
            }

            var target = drawing ? 1f : 0f;
            Heat += (target - Heat) * (1f - (float)Math.Exp(-dt / (drawing ? BuildTau : cool)));
            Glow += (Heat - Glow) * (1f - (float)Math.Exp(-dt / GlowTau));
        }

        /// <summary>The coal's emission (before the colour warming and the slow noise): a resting glow `rest`, flaring on a
        /// drag; times the F12 brightness.</summary>
        public static float Emission(float rest, float glow, float brightness) =>
            (rest + 5.5f * glow * glow + 1.0f * glow) * Math.Max(0f, brightness);
    }
}
