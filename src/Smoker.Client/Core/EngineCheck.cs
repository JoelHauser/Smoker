using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;

namespace Smoker.Client
{
    /// <summary>SPT 5: the engine functions Smoker needs that EFT 1.3.5's own code never calls. The loader maps engine names to the
    /// game's obfuscated ones from a table, and a name missing from it fails at its first call ("ICall ... was not resolved").
    /// Asked once at start-up, logged in one line, so a loader update shows at once what it fixed. Requested from the SPTushonka
    /// team 2026-12-06. Resolving only looks the name up: nothing is called.</summary>
    internal static class EngineCheck
    {
        private delegate void Any();

        private static readonly string[] Needed =
        {
            "UnityEngine.AnimationEventBlittable::FreeEventsInternal",
            "UnityEngine.AnimatorOverrideController::GetClip_Injected",
            "UnityEngine.AnimatorOverrideController::GetOriginalClip_Injected",
            "UnityEngine.AnimatorOverrideController::GetOverrideClip_Injected",
            "UnityEngine.AnimatorOverrideController::Internal_Create_Injected",
            "UnityEngine.AnimatorOverrideController::SetClip_Injected",
            "UnityEngine.AnimatorOverrideController::get_overridesCount_Injected",
            "UnityEngine.Gradient::SetKeys_Injected",
            "UnityEngine.Light::set_bounceIntensity_Injected",
            "UnityEngine.LightProbes::GetInterpolatedProbe_Injected",
            "UnityEngine.Mesh::FromInstanceID_Injected",
            "UnityEngine.ParticleSystem/ColorOverLifetimeModule::set_colorBlittable_Injected",
            "UnityEngine.ParticleSystem/ColorOverLifetimeModule::set_enabled",
            "UnityEngine.ParticleSystem/LimitVelocityOverLifetimeModule::set_dampen",
            "UnityEngine.ParticleSystem/LimitVelocityOverLifetimeModule::set_enabled",
            "UnityEngine.ParticleSystem/MainModule::set_cullingMode",
            "UnityEngine.ParticleSystem/MainModule::set_gravityModifierBlittable_Injected",
            "UnityEngine.ParticleSystem/MainModule::set_playOnAwake",
            "UnityEngine.ParticleSystem/MainModule::set_scalingMode",
            "UnityEngine.ParticleSystem/MainModule::set_simulationSpace",
            "UnityEngine.ParticleSystem/ShapeModule::set_angle",
            "UnityEngine.ParticleSystem/ShapeModule::set_enabled",
            "UnityEngine.ParticleSystem/ShapeModule::set_radius",
            "UnityEngine.ParticleSystem/ShapeModule::set_shapeType",
            "UnityEngine.ParticleSystem/SizeOverLifetimeModule::set_enabled",
            "UnityEngine.ParticleSystem/SizeOverLifetimeModule::set_sizeBlittable_Injected",
            "UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_animation",
            "UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_cycleCount",
            "UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_enabled",
            "UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_frameOverTimeBlittable_Injected",
            "UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_numTilesX",
            "UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_numTilesY",
            "UnityEngine.ParticleSystem/TextureSheetAnimationModule::set_startFrameBlittable_Injected",
            "UnityEngine.ParticleSystemRenderer::set_cameraVelocityScale_Injected",
            "UnityEngine.ParticleSystemRenderer::set_lengthScale_Injected",
            "UnityEngine.ParticleSystemRenderer::set_maxParticleSize_Injected",
            "UnityEngine.ParticleSystemRenderer::set_minParticleSize_Injected",
            "UnityEngine.ParticleSystemRenderer::set_renderMode_Injected",
            "UnityEngine.ParticleSystemRenderer::set_sortMode_Injected",
            "UnityEngine.ParticleSystemRenderer::set_velocityScale_Injected",
            "UnityEngine.ReflectionProbe::set_blendDistance_Injected",
            "UnityEngine.ReflectionProbe::set_boxProjection_Injected",
            "UnityEngine.ReflectionProbe::set_farClipPlane_Injected",
            "UnityEngine.ReflectionProbe::set_hdr_Injected",
            "UnityEngine.ReflectionProbe::set_importance_Injected",
            "UnityEngine.ReflectionProbe::set_nearClipPlane_Injected",
            "UnityEngine.ReflectionProbe::set_resolution_Injected",
            "UnityEngine.RenderSettings::get_ambientProbe_Injected",
            "UnityEngine.RenderSettings::get_sun_Injected",
            "UnityEngine.Renderer::HasPropertyBlock_Injected",
            "UnityEngine.Renderer::Internal_GetPropertyBlockMaterialIndex_Injected",
            "UnityEngine.Rendering.SphericalHarmonicsL2::EvaluateInternal_Injected",
            "UnityEngine.RuntimeAnimatorController::get_animationClips_Injected",
            "UnityEngine.Texture2D::SetPixelDataImplSpan_Injected",
        };

        /// <summary>Names not resolvable in this game build; empty when every one is there.</summary>
        public static List<string> Missing { get; } = new List<string>();

        public static bool Has(string icall) => !Missing.Contains(icall);

        public static void Run()
        {
            Missing.Clear();
            foreach (var name in Needed)
            {
                // (IL2CPP.ResolveICall can't tell: for a missing one it returns a stub that throws only when called)
                try
                {
                    if (IL2CPP.il2cpp_resolve_icall(name) == IntPtr.Zero)
                    {
                        Missing.Add(name);
                    }
                }
                catch (Exception)
                {
                    Missing.Add(name);
                }
            }

            if (Missing.Count == 0)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: all {Needed.Length} engine functions it needs beyond the game's own are there");
                return;
            }

            var blocking = Missing.Exists(n => n.StartsWith("UnityEngine.AnimatorOverrideController::Internal_Create") || n.StartsWith("UnityEngine.AnimatorOverrideController::SetClip"));
            SmokerPlugin.Logger.LogWarning($"Smoker: {Missing.Count} of {Needed.Length} engine functions are missing from this game build" +
                                           (blocking ? " (incl. AnimatorOverrideController: the smoking animations play through a playable graph instead)" : "") +
                                           ": " + string.Join(", ", Missing));
        }
    }
}
