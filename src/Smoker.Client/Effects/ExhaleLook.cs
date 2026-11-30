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
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.70f, 0.70f, 0.72f, 0.10f), new Color(0.78f, 0.78f, 0.80f, 0.16f));
            main.gravityModifier = -0.015f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;

            var slow = exhale.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = 0.12f;
            slow.dampen = 0.08f;
        }
    }
}
