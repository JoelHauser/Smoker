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

        /// <summary>0 while it is lit .. 1 smoked a while: only then does the leaf burn back and grey ash cover the foot. (Joel 2026-12-26: "the
        /// initial ash still appears to grow when lighting, each puff creates it to grow even further".) Time alone moves it, never a puff.</summary>
        public readonly float Settled;

        /// <summary>Where round it (a share of a turn) the flame caught it.</summary>
        public readonly float From;
        private readonly int _seed;

        public CigarLight(float share, float from, int seed, float settled = 0f)
        {
            (Share, From, _seed, Settled) = (share, from, seed, settled);
        }

        /// <summary>How long the ash takes to cover the foot once all of it is alight (s), of a smoke that long: a minute of the usual one's.</summary>
        public static float SettleTime(float smoke) => Math.Max(6f, Math.Min(60f, smoke * 0.12f));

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

        /// <summary>Burnt to ash at `a`, 0..1.</summary>
        public float Ash(float a) => Ramp(Settled * 1.65f - Away(a) * 0.55f);

        /// <summary>The leaf charred at `a`: as the coal gets there.</summary>
        public float Char(float a) => Coal(a);

        /// <summary>Ash over the middle of the foot.</summary>
        public float Middle => Ramp((Settled - 0.3f) / 0.7f);

        /// <summary>How far the leaf has burnt back from the foot, 0..1. The foot's end stays where it was: coal and ash take the leaf's place
        /// (Joel 2026-12-26: they grew out past it, "the 'ash' grows").</summary>
        public float Out => Ramp(Settled);

        /// <summary>The leaf at the foot, 1 as rolled .. charred.</summary>
        public float Leaf => 1f - 0.8f * Ramp(Share / Toasted);
    }
}
