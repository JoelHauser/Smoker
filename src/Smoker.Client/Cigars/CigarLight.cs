using System;

namespace Smoker.Client
{
    /// <summary>How far the fire has got over a cigar's foot. Its rim catches where the flame is under it and the coal creeps round while it is
    /// warmed; each draw then pulls it across the rest, the middle last. Plain C# (tests run it). Lengths in the burning end's
    /// millimetres (CigaretteArt.Burn).</summary>
    internal readonly struct CigarLight
    {
        /// <summary>0 nothing yet .. 1 the whole foot (the meshes are then as a cigarette's).</summary>
        public readonly float Share;

        /// <summary>Where round it (a share of a turn) the flame caught it.</summary>
        public readonly float From;
        private readonly int _seed;

        public CigarLight(float share, float from, int seed)
        {
            (Share, From, _seed) = (share, from, seed);
        }

        /// <summary>The most the flame alone lights, before the first draw.</summary>
        public const float Toasted = 0.36f;

        /// <summary>The share a moment later: warmed, drawn on, or left (it goes on creeping, slowly, once it has been drawn on).</summary>
        public static float Next(float share, float dt, bool drawing, bool drawnOn)
        {
            if (drawing)
            {
                return Math.Min(1f, share + 0.29f * dt);
            }

            return drawnOn ? Math.Min(1f, share + 0.03f * dt) : Math.Max(share, Math.Min(Toasted, share + 0.15f * dt));
        }

        private static float Ramp(float x)
        {
            x = Math.Max(0f, Math.Min(1f, x));
            return x * x * (3f - 2f * x);
        }

        /// <summary>How far round from where it caught, 0..1, with a ragged edge.</summary>
        private float Away(float a)
        {
            var d = a - From;
            d = Math.Abs(d - (float)Math.Round(d)) * 2f;
            return Math.Max(0f, Math.Min(1.1f, d + (CigaretteArt.Front(a, 0f, _seed + 91) * 0.12f)));
        }

        /// <summary>Alight at `a` round it, 0..1.</summary>
        public float Coal(float a) => Ramp((Share * 1.4f - Away(a)) / 0.25f);

        /// <summary>Burnt to ash at `a`, 0..1: a while behind the coal.</summary>
        public float Ash(float a) => Ramp((Share * 1.75f - Away(a) - 0.25f) / 0.4f);

        /// <summary>Ash over the middle of the foot.</summary>
        public float Middle => Ramp((Share - 0.55f) / 0.4f);

        /// <summary>How far the burn line has moved out to where it stays, 0..1 (at first it is on the foot itself).</summary>
        public float Out => Ramp(Share / 0.9f);

        /// <summary>The leaf at the foot, 1 as rolled .. charred.</summary>
        public float Leaf => 1f - 0.8f * Ramp(Share / Toasted);
    }
}
