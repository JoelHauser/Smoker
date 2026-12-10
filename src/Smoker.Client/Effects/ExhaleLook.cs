using System.Collections.Generic;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>Exhale particle settings. The shipped prefab spawned 18-28 particles at 32% alpha in one burst,
    /// which stacked to an opaque glowing ball near the eye; a breath is a thin plume that drifts and slows.</summary>
    internal static class ExhaleLook
    {
        private static readonly HashSet<int> Done = new HashSet<int>();

        public static void Apply(ParticleSystem exhale)
        {
            if (exhale == null || !Done.Add(exhale.GetInstanceID()))
            {
                return;
            }

            var main = exhale.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient { m_Mode = ParticleSystemGradientMode.TwoColors, m_ColorMin = new Color { r = 0.70f, g = 0.70f, b = 0.72f, a = 0.10f }, m_ColorMax = new Color { r = 0.78f, g = 0.78f, b = 0.80f, a = 0.16f } };
            EngineSafe.Set("ParticleSystem.main.gravityModifier", () => main.gravityModifier = -0.015f);
            ParticleModules.SimulationSpace(exhale, ParticleSystemSimulationSpace.World);
            ParticleModules.ScalingMode(exhale, ParticleSystemScalingMode.Shape);

            var slow = exhale.limitVelocityOverLifetime;
            EngineSafe.Set("LimitVelocityOverLifetime.enabled", () => slow.enabled = true);
            slow.limit = 0.12f;
            EngineSafe.Set("LimitVelocityOverLifetime.dampen", () => slow.dampen = 0.08f);
        }
    }
}
