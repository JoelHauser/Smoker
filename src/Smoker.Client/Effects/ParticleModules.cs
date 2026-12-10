using System;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The particle modules EFT 1.3.5's build stripped (ShapeModule, ColorOverLifetimeModule, SizeOverLifetimeModule,
    /// TextureSheetAnimationModule: the game never sets them from code, so their C# wrappers are gone from the interop). Unity's
    /// native setters are still in the player and are called here directly, the way Il2CppInterop calls the methods it
    /// unstrips: the module struct's `this` is a pointer to the ParticleSystem's IL2CPP object pointer (the struct's only
    /// field), curves and gradients go as their *Blittable structs. Names and signatures from BepInEx\unity-libs (the game's
    /// Unity version). Each setter is resolved on first use; a failure is logged once and that setter becomes a no-op, so a
    /// renamed icall costs a look, never the plugin.</summary>
    internal static unsafe class ParticleModules
    {
        private delegate void SetBool(IntPtr self, byte value);
        private delegate void SetInt(IntPtr self, int value);
        private delegate void SetFloat(IntPtr self, float value);
        private delegate void SetPtr(IntPtr self, IntPtr value);

        private const string Ps = "UnityEngine.ParticleSystem/";

        // MainModule: its interop setters call these as "ParticleSystem+MainModule::...", a name the game doesn't answer to
        // (2026-12-09); the native ones are registered as "ParticleSystem/MainModule::..."
        private static readonly Lazy<SetInt> MainSimulationSpace = Resolve<SetInt>("MainModule::set_simulationSpace");
        private static readonly Lazy<SetInt> MainScalingMode = Resolve<SetInt>("MainModule::set_scalingMode");
        private static readonly Lazy<SetBool> MainPlayOnAwake = Resolve<SetBool>("MainModule::set_playOnAwake");

        private static readonly Lazy<SetBool> ShapeEnabled = Resolve<SetBool>("ShapeModule::set_enabled");
        private static readonly Lazy<SetInt> ShapeType = Resolve<SetInt>("ShapeModule::set_shapeType");
        private static readonly Lazy<SetFloat> ShapeAngle = Resolve<SetFloat>("ShapeModule::set_angle");
        private static readonly Lazy<SetFloat> ShapeRadius = Resolve<SetFloat>("ShapeModule::set_radius");

        private static readonly Lazy<SetBool> ColorEnabled = Resolve<SetBool>("ColorOverLifetimeModule::set_enabled");
        private static readonly Lazy<SetPtr> ColorGradient = Resolve<SetPtr>("ColorOverLifetimeModule::set_colorBlittable_Injected");

        private static readonly Lazy<SetBool> SizeEnabled = Resolve<SetBool>("SizeOverLifetimeModule::set_enabled");
        private static readonly Lazy<SetPtr> SizeCurve = Resolve<SetPtr>("SizeOverLifetimeModule::set_sizeBlittable_Injected");

        private static readonly Lazy<SetBool> SheetEnabled = Resolve<SetBool>("TextureSheetAnimationModule::set_enabled");
        private static readonly Lazy<SetInt> SheetTilesX = Resolve<SetInt>("TextureSheetAnimationModule::set_numTilesX");
        private static readonly Lazy<SetInt> SheetTilesY = Resolve<SetInt>("TextureSheetAnimationModule::set_numTilesY");
        private static readonly Lazy<SetInt> SheetAnimation = Resolve<SetInt>("TextureSheetAnimationModule::set_animation");
        private static readonly Lazy<SetInt> SheetCycles = Resolve<SetInt>("TextureSheetAnimationModule::set_cycleCount");
        private static readonly Lazy<SetPtr> SheetFrameOverTime = Resolve<SetPtr>("TextureSheetAnimationModule::set_frameOverTimeBlittable_Injected");
        private static readonly Lazy<SetPtr> SheetStartFrame = Resolve<SetPtr>("TextureSheetAnimationModule::set_startFrameBlittable_Injected");

        private static Lazy<T> Resolve<T>(string name) where T : Delegate => new Lazy<T>(() =>
        {
            try
            {
                // IL2CPP.ResolveICall never throws for a missing one: it hands back a stub that throws "was not resolved"
                // when called. Ask the resolver directly and leave the setting at its default when it has nothing.
                if (IL2CPP.il2cpp_resolve_icall(Ps + name) == IntPtr.Zero)
                {
                    SmokerPlugin.Logger?.LogInfo($"Smoker: particle setting {name} isn't in this game build; left at its default (cosmetic)");
                    return null;
                }

                return IL2CPP.ResolveICall<T>(Ps + name);
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger?.LogWarning($"Smoker: particle setting {name} not found in this game build ({ex.Message}); left at its default");
                return null;
            }
        });

        // ---- main ----

        public static void SimulationSpace(ParticleSystem ps, ParticleSystemSimulationSpace space)
        {
            var self = ps.Pointer;
            MainSimulationSpace.Value?.Invoke((IntPtr)(&self), (int)space);
        }

        public static void ScalingMode(ParticleSystem ps, ParticleSystemScalingMode mode)
        {
            var self = ps.Pointer;
            MainScalingMode.Value?.Invoke((IntPtr)(&self), (int)mode);
        }

        public static void PlayOnAwake(ParticleSystem ps, bool play)
        {
            var self = ps.Pointer;
            MainPlayOnAwake.Value?.Invoke((IntPtr)(&self), play ? (byte)1 : (byte)0);
        }

        // ---- shape ----

        public static void Shape(ParticleSystem ps, bool enabled)
        {
            var self = ps.Pointer;
            ShapeEnabled.Value?.Invoke((IntPtr)(&self), enabled ? (byte)1 : (byte)0);
        }

        public static void ShapeCone(ParticleSystem ps, float angle, float radius)
        {
            var self = ps.Pointer;
            var p = (IntPtr)(&self);
            ShapeEnabled.Value?.Invoke(p, 1);
            ShapeType.Value?.Invoke(p, (int)ParticleSystemShapeType.Cone);
            ShapeAngle.Value?.Invoke(p, angle);
            ShapeRadius.Value?.Invoke(p, radius);
        }

        // ---- colour over lifetime ----

        public static void ColorOverLifetime(ParticleSystem ps, Gradient gradient)
        {
            var self = ps.Pointer;
            var p = (IntPtr)(&self);
            ColorEnabled.Value?.Invoke(p, 1);
            var g = new ParticleSystem.MinMaxGradientBlittable
            {
                m_Mode = ParticleSystemGradientMode.Gradient,
                m_GradientMax = gradient.m_Ptr,
            };
            ColorGradient.Value?.Invoke(p, (IntPtr)(&g));
        }

        // ---- size over lifetime ----

        public static void SizeOverLifetime(ParticleSystem ps, float multiplier, AnimationCurve curve)
        {
            var self = ps.Pointer;
            var p = (IntPtr)(&self);
            SizeEnabled.Value?.Invoke(p, 1);
            var c = new ParticleSystem.MinMaxCurveBlittable
            {
                m_Mode = ParticleSystemCurveMode.Curve,
                m_CurveMultiplier = multiplier,
                m_CurveMax = curve.m_Ptr,
            };
            SizeCurve.Value?.Invoke(p, (IntPtr)(&c));
        }

        // ---- texture sheet ----

        /// <summary>A whole-sheet animation that holds one random tile per particle for its life (frame over time 0, start
        /// frame random between 0 and the last tile).</summary>
        public static void RandomTile(ParticleSystem ps, int tilesX, int tilesY)
        {
            var self = ps.Pointer;
            var p = (IntPtr)(&self);
            SheetEnabled.Value?.Invoke(p, 1);
            SheetTilesX.Value?.Invoke(p, tilesX);
            SheetTilesY.Value?.Invoke(p, tilesY);
            SheetAnimation.Value?.Invoke(p, (int)ParticleSystemAnimationType.WholeSheet);
            var still = new ParticleSystem.MinMaxCurveBlittable { m_Mode = ParticleSystemCurveMode.Constant, m_CurveMultiplier = 1f };
            SheetFrameOverTime.Value?.Invoke(p, (IntPtr)(&still));
            var start = new ParticleSystem.MinMaxCurveBlittable
            {
                m_Mode = ParticleSystemCurveMode.TwoConstants,
                m_CurveMultiplier = 1f,
                m_ConstantMin = 0f,
                m_ConstantMax = tilesX * tilesY - 0.01f,
            };
            SheetStartFrame.Value?.Invoke(p, (IntPtr)(&start));
            SheetCycles.Value?.Invoke(p, 1);
        }
    }
}
