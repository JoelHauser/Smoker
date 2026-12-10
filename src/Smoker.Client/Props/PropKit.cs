using System;
using System.Linq;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The props the hands hold, built in code from PropLayout and CigaretteArt: the cigarette, the lighter (its
    /// flame root; the model is added per smoke by HandsSetup) and the plain exhale. Each is an inactive template kept for
    /// the session and copied onto a hands prefab when a smoke starts.
    ///
    /// The bundle supplies only the shaders, through three bare carrier materials (tools/clips/bundle_clean.py):
    /// a built game can't Shader.Find Standard or the legacy particle shader, so every material here is a copy of one of
    /// them, and the compiled variants are the ones the bundle ships (Standard with and without _EMISSION).</summary>
    internal static class PropKit
    {
        public const string OpaqueName = "smoker_opaque";
        public const string GlowName = "smoker_glow";
        public const string ParticlesName = "smoker_particles";

        /// <summary>Standard, opaque: cloned for every procedural part (paper, tools, matches).</summary>
        public static Material Opaque { get; private set; }

        /// <summary>Standard with _EMISSION: the coal and the ash.</summary>
        public static Material Glow { get; private set; }

        /// <summary>Legacy alpha-blended particles: the smoke, the exhale and (re-shaded additive) the flames.</summary>
        public static Material Particles { get; private set; }

        public static GameObject Cigarette { get; private set; }
        public static GameObject Lighter { get; private set; }
        public static GameObject Exhale { get; private set; }

        public static bool Ready => Cigarette != null && Lighter != null && Particles != null && Exhale != null;

        /// <summary>Takes the carriers from the loaded bundle and builds the templates. False (with the reason logged) if the
        /// bundle lacks a carrier or a template can't be built: smoking then keeps the game's snack look.</summary>
        public static bool Build(AssetBundle bundle)
        {
            var materials = bundle.LoadAllOf<Material>();
            Opaque = materials.FirstOrDefault(m => m.name == OpaqueName);
            Glow = materials.FirstOrDefault(m => m.name == GlowName);
            Particles = materials.FirstOrDefault(m => m.name == ParticlesName);
            var missing = new[] { (OpaqueName, Opaque), (GlowName, Glow), (ParticlesName, Particles) }.Where(p => p.Item2 == null).Select(p => p.Item1).ToList();
            if (missing.Count > 0)
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: the bundle has no {string.Join(", ", missing)}: it is older than this DLL, install them together");
                return false;
            }

            GameShaders(Opaque, Glow, Particles);
            try
            {
                Cigarette = CigaretteLook.BuildCigarette(Opaque, Glow);
                Lighter = BuildLighter();
                Exhale = BuildExhale(Particles);
                return true;
            }
            catch (Exception ex)
            {
                SmokerPlugin.Logger.LogError($"Smoker: could not build the props: {ex}");
                return false;
            }
        }

        /// <summary>SPT 5: the bundle was built with Unity 2022.3 and its two shaders (Standard, Legacy Shaders/Particles/Alpha
        /// Blended) are compiled for it. The game is Unity 6; a shader it can't run is swapped for the game's own of that name,
        /// which every carrier material's properties are made for. Logged, so the first run says which way it went.</summary>
        private static void GameShaders(params Material[] materials)
        {
            foreach (var m in materials)
            {
                var have = m.shader;
                var name = have != null ? have.name : "";
                if (have != null && have.isSupported)
                {
                    SmokerPlugin.Logger.LogInfo($"Smoker: {m.name}: the bundle's {name} runs");
                    continue;
                }

                var game = string.IsNullOrEmpty(name) ? null : Shader.Find(name);
                if (game != null && game.isSupported)
                {
                    m.shader = game;
                    SmokerPlugin.Logger.LogInfo($"Smoker: {m.name}: the bundle's {name} doesn't run on this Unity, the game's own is used");
                }
                else
                {
                    SmokerPlugin.Logger.LogWarning($"Smoker: {m.name}: neither the bundle's nor the game's {(name.Length > 0 ? name : "shader")} runs: it may draw pink");
                }
            }
        }

        /// <summary>An inactive template root, kept across scenes.</summary>
        internal static GameObject Template(string name)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(go);
            return go;
        }

        private static GameObject BuildLighter()
        {
            var lighter = Template(PropLayout.Lighter);
            var flame = new GameObject(PropLayout.Flame).transform;
            flame.SetParent(lighter.transform, false);
            flame.localPosition = PropLayout.FlamePosition;
            flame.localRotation = PropLayout.FlameRotation;
            flame.localScale = PropLayout.FlameScale;
            return lighter;
        }

        /// <summary>The plain exhale: a particle system emitted from code (SmokeEvents.Plume, ObservedSmoke), shaped by
        /// ExhaleLook. Used when the full exhale (ExhaleFx) can't run, and for other players.</summary>
        private static GameObject BuildExhale(Material particles)
        {
            var exhale = Template(PropLayout.Exhale);
            exhale.transform.localPosition = PropLayout.ExhalePosition;
            exhale.transform.localRotation = PropLayout.ExhaleRotation;
            var ps = exhale.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            ParticleModules.PlayOnAwake(ps, false);
            main.loop = false;
            main.maxParticles = 120;
            ParticleModules.SimulationSpace(ps, ParticleSystemSimulationSpace.World);

            var emission = ps.emission;
            emission.enabled = false;

            ParticleModules.ShapeCone(ps, 12f, 0.006f);

            var fade = new Gradient();
            // SPT 5: Gradient.SetKeys has no native function in this game build; the key setters do
            fade.colorKeys = new[] { new GradientColorKey(UMath.ColorWhite, 0f), new GradientColorKey(UMath.ColorWhite, 1f) };
            fade.alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) };
            ParticleModules.ColorOverLifetime(ps, fade);

            ParticleModules.SizeOverLifetime(ps, 1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));

            var renderer = exhale.GetComponent<ParticleSystemRenderer>();
            EngineSafe.Set("ParticleSystemRenderer.renderMode", () => renderer.renderMode = ParticleSystemRenderMode.Billboard);
            renderer.sharedMaterial = CigaretteLook.SmokeMaterial(particles);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ExhaleLook.Apply(ps);
            return exhale;
        }
    }
}
