using System;

namespace Smoker.Client
{
    /// <summary>From the light around the smoke to how it is drawn (plain C#, tests run it). The particles are unlit, so their
    /// colour is the light they would scatter: pale grey where it is lit, dimmer and thinner where it is dark, never black
    /// (that read as dark blots in front of a lit wall) and never brighter than its albedo (self-lit in the dark).</summary>
    internal static class SmokeShade
    {
        /// <summary>Readings this low can't be told from "the scene has no data here" (EFT's light probes read 0.002 on a lit
        /// Factory): the smoke takes a middle light then, instead of trusting the number.</summary>
        public const float Trust = 0.02f;

        /// <summary>The light level used when there is nothing to go on (0 dark .. 1 bright).</summary>
        public const float Unknown = 0.55f;

        /// <summary>The air's light: the stronger of the light probes and the ambient probe, plus a share of the sun when the
        /// way to it is clear (a white surface facing the sun gets far more; smoke scatters part of it).</summary>
        public static float Light(float probe, float ambient, float sun) =>
            Math.Max(0f, Math.Max(probe, ambient)) + 0.35f * Math.Max(0f, sun);

        /// <summary>Colour scale (times the albedo) and opacity scale for a light level. Gently compressed: dark places get
        /// dimmer, thinner smoke, but the colour stays at least 55% of the albedo.</summary>
        public static (float Colour, float Alpha) Map(float light)
        {
            var k = Level(light);
            return (0.55f + 0.45f * k, 0.65f + 0.35f * k);
        }

        /// <summary>0 dark .. 1 bright; Unknown below Trust.</summary>
        public static float Level(float light)
        {
            if (float.IsNaN(light) || light < Trust)
            {
                return Unknown;
            }

            var k = 1.25f * (float)Math.Pow(light, 0.55);
            return k < 0f ? 0f : k > 1f ? 1f : k;
        }
    }
}
