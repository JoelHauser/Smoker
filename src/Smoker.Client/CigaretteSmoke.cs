using UnityEngine;
using UnityEngine.Rendering;

namespace Smoker.Client
{
    /// <summary>Smoke from a cigarette's lit tip (also a match's head, a thrown cigarette). The motion is TipPlume
    /// (SmokeSim.cs: plain C#, the same code the offline renderer runs); this only feeds it and draws its particles
    /// through a ParticleSystem with every module off. Not parented: the owner feeds the tip's final position each
    /// frame (from onBeforeRender; Unity emits particles before EFT places the first-person rig), each particle starts
    /// there, and what is already out moves with the air only, never with the hand.
    ///
    /// 2026-11-26 rework (Joel: "smoke still looks unnatural"): the ribbon threads (camera-facing strips: flat, with a
    /// fixed two-line texture and a regular double helix), Unity's noise module (not divergence-free: it bunched the
    /// strand into knots) and the lumpy stretched wisps are gone. One stream of small soft round particles, ~1-2 mm
    /// apart, stretched along their motion so they merge into one strand; it rises laminar, then curls in a
    /// divergence-free eddy field and widens and thins by diffusion.</summary>
    internal sealed class CigaretteSmoke
    {
        private readonly GameObject _root;
        private readonly SmokeDriver _driver;

        private CigaretteSmoke(GameObject root, SmokeDriver driver)
        {
            _root = root;
            _driver = driver;
        }

        public bool Alive => _root != null;

        public static CigaretteSmoke Create(string name, Material material)
        {
            if (material == null)
            {
                return null;
            }

            var root = new GameObject(name);
            root.SetActive(false);
            var driver = root.AddComponent<SmokeDriver>();
            driver.Plume = new TipPlume((uint)Random.Range(1, int.MaxValue));
            driver.Draw = SmokeDraw.System(root.transform, "Plume", TipPlume.Capacity, material, true, 0.018f, 0.25f);
            root.SetActive(true);
            return new CigaretteSmoke(root, driver);
        }

        /// <summary>One frame of smoke from `tip` (world, as rendered). rate (particles/s in the old model; 40 at rest)
        /// and density together set how much smoke comes off (the particle spacing is fixed); 0 is a pause, the strand
        /// breaks. handVelocity is the tip's own velocity, of which the smoke keeps a little, briefly.</summary>
        public void Feed(Vector3 tip, Vector3 handVelocity, float dt, float rate, float density)
        {
            if (_root == null)
            {
                return;
            }

            _driver.Feed(tip, handVelocity, dt, rate / 40f * density);
        }

        /// <summary>A pause: the next smoke starts a new strand.</summary>
        public void Break()
        {
            if (_root != null)
            {
                _driver.Plume.Break();
            }
        }

        /// <summary>Stop making smoke, let what is out fade, then go.</summary>
        public void Retire(float after = 4f)
        {
            if (_root != null)
            {
                Object.Destroy(_root, after);
            }
        }

        public void DestroyNow()
        {
            if (_root != null)
            {
                Object.Destroy(_root);
            }
        }
    }

    /// <summary>Runs a TipPlume every frame (whether or not anyone feeds it, so smoke already out keeps moving after a
    /// pause) and draws it. Ticks from onBeforeRender, after the rig is placed.</summary>
    internal sealed class SmokeDriver : MonoBehaviour
    {
        public TipPlume Plume;
        public ParticleSystem Draw;
        private readonly SmokeLight _light = new SmokeLight();
        private ParticleSystem.Particle[] _out;
        private int _steppedFrame = -1;
        private float _tint = 1f;

        public void Feed(Vector3 tip, Vector3 velocity, float dt, float strength)
        {
            if (strength <= 0f)
            {
                Plume.Break();
                return;
            }

            _tint = _light.Tint(tip);
            Plume.Emit(SmokeDraw.ToV3(tip), SmokeDraw.ToV3(velocity), dt, strength);
        }

        private void OnEnable() => Application.onBeforeRender += Frame;

        private void OnDisable() => Application.onBeforeRender -= Frame;

        private void Frame()
        {
            if (Plume == null || Draw == null || _steppedFrame == Time.frameCount)
            {
                return;
            }

            _steppedFrame = Time.frameCount;
            try
            {
                Plume.Step(Time.deltaTime);
                var cam = Camera.main;
                if (cam != null)
                {
                    Plume.FadeNear(SmokeDraw.ToV3(cam.transform.position));
                }

                SmokeDraw.Upload(Draw, Plume, ref _out, SmokeDraw.TipAlbedo * _tint, null);
            }
            catch (System.Exception ex)
            {
                // cosmetic: log once and stop drawing rather than throw every frame
                SmokerPlugin.Log.LogWarning($"Smoker: tip smoke stopped: {ex.Message}");
                Plume = null;
            }
        }
    }

    /// <summary>Copying a SmokeParticles into a ParticleSystem used only as a renderer (every module off, nothing
    /// emitted by Unity), with the legacy alpha-blended particle shader the bundle ships (colour = vertex colour x
    /// texture, at the neutral 0.5 tint): the vertex colour is the smoke's lit colour (albedo x the light around it,
    /// so it never outshines the scene), its alpha the smoke's opacity.</summary>
    internal static class SmokeDraw
    {
        // tip (side-stream) smoke is fine and scatters blue; exhaled smoke is wetter, larger droplets: whiter, greyer
        public static readonly Color TipAlbedo = new Color(0.62f, 0.66f, 0.74f);
        public static readonly Color BreathAlbedo = new Color(0.72f, 0.72f, 0.73f);

        public static Vector3 ToUnity(V3 v) => new Vector3(v.X, v.Y, v.Z);

        public static V3 ToV3(Vector3 v) => new V3(v.x, v.y, v.z);

        /// <param name="velocityScale">Stretched: extra length per m/s of drawn velocity.</param>
        /// <param name="maxScreen">Largest a particle may be drawn, as a share of the screen.</param>
        public static ParticleSystem System(Transform parent, string name, int max, Material material, bool stretched,
            float velocityScale, float maxScreen)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startLifetime = 10f;
            main.gravityModifier = 0f;
            main.maxParticles = max;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.minParticleSize = 0f;
            r.maxParticleSize = maxScreen;
            if (stretched)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 1f;
                r.velocityScale = velocityScale;
                r.cameraVelocityScale = 0f;
            }
            else
            {
                r.renderMode = ParticleSystemRenderMode.Billboard;
            }

            go.SetActive(true);
            ps.Play();
            return ps;
        }

        /// <summary>The sim's particles into the system; which: null = all, else only those it accepts.</summary>
        public static void Upload(ParticleSystem ps, SmokeParticles sim, ref ParticleSystem.Particle[] buffer, Color lit,
            System.Func<int, bool> which)
        {
            if (buffer == null || buffer.Length < sim.Max)
            {
                buffer = new ParticleSystem.Particle[sim.Max];
            }

            var n = 0;
            for (var i = 0; i < sim.Count; i++)
            {
                if (which != null && !which(i))
                {
                    continue;
                }

                var shade = sim.Shade[i];
                buffer[n++] = new ParticleSystem.Particle
                {
                    position = ToUnity(sim.Pos[i]),
                    velocity = ToUnity(sim.Draw[i]),
                    startSize = sim.Size[i],
                    rotation = sim.Rot[i],
                    angularVelocity = 0f,
                    startLifetime = sim.Life[i] + 1f,
                    remainingLifetime = sim.Life[i] + 1f - sim.Age[i],
                    randomSeed = sim.Seed[i],
                    startColor = new Color(Mathf.Clamp01(lit.r * shade), Mathf.Clamp01(lit.g * shade), Mathf.Clamp01(lit.b * shade),
                        Mathf.Clamp01(sim.Alpha[i])),
                };
            }

            ps.SetParticles(buffer, n);
        }
    }

    /// <summary>How brightly lit the air around a point is, from the scene's light probes (their irradiance: the light
    /// a white diffuse surface there gets), so unlit smoke particles take the room's light: grey in shade, faint in the
    /// dark, never glowing. Sampled a few times a second; 1 where there are no probes.
    /// (Was sqrt(lum) x 1.5 floored at 0.28, on a 0.9 white: at night and indoors the smoke stayed a glowing light grey.)</summary>
    internal sealed class SmokeLight
    {
        private static readonly Vector3[] Directions = { Vector3.up, Vector3.down, Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
        private readonly Color[] _results = new Color[6];
        private float _at = -10f;
        private float _tint = 1f;
        private bool _failed, _sampled;

        /// <summary>The last probe luminance read (-1: none yet, 0: no probes), for the diagnostics log.</summary>
        public float Lum { get; private set; } = -1f;

        public float Tint(Vector3 position)
        {
            if (_failed || Time.time - _at < 0.3f)
            {
                return _tint;
            }

            _at = Time.time;
            try
            {
                LightProbes.GetInterpolatedProbe(position, null, out SphericalHarmonicsL2 sh);
                sh.Evaluate(Directions, _results);
                var sum = 0f;
                foreach (var c in _results)
                {
                    sum += 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                }

                var lum = sum / _results.Length;
                Lum = lum;
                // no probes: all zero; keep full brightness. Gently compressed (lifted a little in the dark, where the eye
                // adapts), but no floor that makes it glow
                var target = lum <= 1e-4f ? 1f : Mathf.Clamp(1.25f * Mathf.Pow(lum, 0.55f), 0.06f, 1f);
                _tint = _sampled ? Mathf.Lerp(_tint, target, 0.5f) : target;
                _sampled = true;
            }
            catch
            {
                _failed = true;
                _tint = 1f;
            }

            return _tint;
        }
    }
}
