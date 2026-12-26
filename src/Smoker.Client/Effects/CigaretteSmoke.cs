using UnityEngine;
using UnityEngine.Rendering;

namespace Smoker.Client
{
    /// <summary>Smoke from a cigarette's lit tip (also a thrown cigarette). The motion is TipPlume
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
                _driver.Plume?.Break();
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
        public SmokeDriver(System.IntPtr pointer) : base(pointer) { }

        public TipPlume Plume;
        public ParticleSystem Draw;
        private readonly SmokeLight _light = new SmokeLight();
        private ParticleSystem.Particle[] _out;
        private int _steppedFrame = -1;
        private bool _drawn;
        private float _tint = 1f, _alpha = 1f;

        public void Feed(Vector3 tip, Vector3 velocity, float dt, float strength)
        {
            if (Plume == null)
            {
                return;         // stopped after a failure
            }

            if (strength <= 0f)
            {
                Plume.Break();
                return;
            }

            _tint = _light.Tint(tip);
            _alpha = _light.Alpha;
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
            if (Plume.Count == 0 && !_drawn)
            {
                return;             // nothing out and nothing left on screen
            }

            try
            {
                Plume.Step(Time.deltaTime);
                var cam = Camera.main;
                if (cam != null)
                {
                    Plume.FadeNear(SmokeDraw.ToV3(cam.transform.position));
                }

                SmokeDraw.Upload(Draw, Plume, ref _out, UMath.Mul(SmokeDraw.TipAlbedo, _tint), _alpha, null);
                _drawn = Plume.Count > 0;
            }
            catch (System.Exception ex)
            {
                // cosmetic: log once and stop drawing rather than throw every frame
                SmokerPlugin.Logger.LogWarning($"Smoker: tip smoke stopped: {ex.Message}");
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
        public static readonly Color TipAlbedo = new Color { r = 0.62f, g = 0.66f, b = 0.74f, a = 1f };
        public static readonly Color BreathAlbedo = new Color { r = 0.72f, g = 0.72f, b = 0.73f, a = 1f };

        public static Vector3 ToUnity(V3 v) => new Vector3 { x = v.X, y = v.Y, z = v.Z };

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
            ParticleModules.PlayOnAwake(ps, false);
            main.loop = true;
            ParticleModules.SimulationSpace(ps, ParticleSystemSimulationSpace.World);
            main.startSpeed = 0f;
            main.startLifetime = 10f;
            EngineSafe.Set("ParticleSystem.main.gravityModifier", () => main.gravityModifier = 0f);
            main.maxParticles = max;
            EngineSafe.Set("ParticleSystem.main.cullingMode", () => main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate);
            var emission = ps.emission;
            emission.enabled = false;
            ParticleModules.Shape(ps, false);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            EngineSafe.Set("ParticleSystemRenderer.sortMode", () => r.sortMode = ParticleSystemSortMode.Distance);
            EngineSafe.Set("ParticleSystemRenderer.minParticleSize", () => r.minParticleSize = 0f);
            EngineSafe.Set("ParticleSystemRenderer.maxParticleSize", () => r.maxParticleSize = maxScreen);
            if (stretched)
            {
                EngineSafe.Set("ParticleSystemRenderer.renderMode", () => r.renderMode = ParticleSystemRenderMode.Stretch);
                EngineSafe.Set("ParticleSystemRenderer.lengthScale", () => r.lengthScale = 1f);
                EngineSafe.Set("ParticleSystemRenderer.velocityScale", () => r.velocityScale = velocityScale);
                EngineSafe.Set("ParticleSystemRenderer.cameraVelocityScale", () => r.cameraVelocityScale = 0f);
            }
            else
            {
                EngineSafe.Set("ParticleSystemRenderer.renderMode", () => r.renderMode = ParticleSystemRenderMode.Billboard);
            }

            go.SetActive(true);
            ps.Play();
            return ps;
        }

        /// <summary>Below this opacity (a 255th) a particle can't change a pixel: it is left out rather than drawn as an
        /// invisible quad (the breath's billows near the eye are large; FadeNear zeroes many of them).</summary>
        public const float MinAlpha = 1f / 255f;

        /// <summary>The sim's particles into the system; which: null = all, else only those it accepts. alphaScale: the
        /// light's and the F12 opacity's share.</summary>
        public static void Upload(ParticleSystem ps, SmokeParticles sim, ref ParticleSystem.Particle[] buffer, Color lit,
            float alphaScale, System.Func<int, bool> which)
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

                var alpha = UMath.Clamp01(sim.Alpha[i] * alphaScale);
                if (alpha < MinAlpha)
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
                    startColor = UMath.ToColor32(new Color { r = UMath.Clamp01(lit.r * shade), g = UMath.Clamp01(lit.g * shade), b = UMath.Clamp01(lit.b * shade), a = alpha }),
                };
            }

            ps.SetParticles(buffer, n);
        }
    }

    /// <summary>How brightly lit the air around a point is, for unlit smoke particles (the legacy particle shader the bundle
    /// ships ignores scene lights): the strongest of the scene's light probes there, its ambient probe, and the sun if
    /// nothing blocks the way to it (one raycast). Sampled a few times a second; SmokeShade turns it into the smoke's
    /// colour and opacity.
    /// 2026-11-26: the light probes alone read 0.002 on a lit Factory (EFT lights most of its scenes with realtime lights
    /// the probes don't hold), which drew every smoke at 6% brightness: dark grey blots and ribbons.</summary>
    internal sealed class SmokeLight
    {
        private static readonly Vector3[] Directions = { UMath.Vector3Up, UMath.Vector3Down, UMath.Vector3Forward, UMath.Vector3Back, UMath.Vector3Left, UMath.Vector3Right };
        private static int _mask = -1;
        private static Light _sun;
        private static int _sunSearchedIn = -1;
        private readonly Color[] _results = new Color[6];
        private float _at = -10f;
        private float _tint = 1f, _alpha = 1f;
        private bool _sampled;

        /// <summary>The last readings (-1: none yet), for the diagnostics log.</summary>
        public float Probe { get; private set; } = -1f;
        public float Ambient { get; private set; } = -1f;
        public float Sun { get; private set; } = -1f;
        public bool SunBlocked { get; private set; }

        /// <summary>The smoke's opacity share from the light (1 in a lit place, less in the dark), F12 opacity included.</summary>
        public float Alpha => _alpha * (SmokerPlugin.SmokeOpacity != null ? SmokerPlugin.SmokeOpacity.Value : 1f);

        public string Describe() =>
            $"light probes {Probe:0.000}, ambient {Ambient:0.000}, sun {Sun:0.000}{(SunBlocked ? " (blocked)" : "")} -> colour {_tint:0.00}, opacity {_alpha:0.00}";

        /// <summary>The smoke's colour scale (times its albedo), F12 brightness included.</summary>
        public float Tint(Vector3 position)
        {
            var user = SmokerPlugin.SmokeBrightness != null ? SmokerPlugin.SmokeBrightness.Value : 1f;
            if (Time.time - _at < 0.3f)
            {
                return _tint * user;
            }

            _at = Time.time;
            Read(position);
            return _tint * user;
        }

        /// <summary>(apart from Tint, which runs every frame: the lambdas below are made on entry)</summary>
        private void Read(Vector3 position)
        {
            Probe = Sample(() =>
            {
                return EngineSafe.Get("LightProbes.GetInterpolatedProbe", () =>
                {
                    LightProbes.GetInterpolatedProbe(position, null, out SphericalHarmonicsL2 sh);
                    return Luminance(sh);
                }, 0f);
            });
            Ambient = Sample(() => EngineSafe.Get("RenderSettings.ambientProbe", () => Luminance(RenderSettings.ambientProbe), 0f));
            Sun = Sample(() => SunAt(position));
            var (colour, alpha) = SmokeShade.Map(SmokeShade.Light(Probe, Ambient, Sun));
            _tint = _sampled ? UMath.Lerp(_tint, colour, 0.5f) : colour;
            _alpha = _sampled ? UMath.Lerp(_alpha, alpha, 0.5f) : alpha;
            _sampled = true;
        }

        private float Luminance(SphericalHarmonicsL2 sh)
        {
            sh.Evaluate(Directions, _results);
            var sum = 0f;
            foreach (var c in _results)
            {
                sum += 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            }

            return sum / _results.Length;
        }

        /// <summary>The scene's sun. Looked for as a raid starts (SmokeWarmup): the search goes through every light of the map.</summary>
        public static Light FindSun()
        {
            var sun = EngineSafe.Get("RenderSettings.sun", () => RenderSettings.sun, null);
            if (sun != null)
            {
                return sun;
            }

            // the scene doesn't name its sun: the strongest directional light, looked up once per scene (a search of
            // every light is too slow to repeat)
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().handle;
            if (_sun == null && _sunSearchedIn != scene)
            {
                _sunSearchedIn = scene;
                var best = 0f;
                foreach (var l in Object.FindObjectsOfType<Light>())
                {
                    if (l != null && l.type == LightType.Directional && l.isActiveAndEnabled && l.intensity > best)
                    {
                        best = l.intensity;
                        _sun = l;
                    }
                }
            }

            return _sun;
        }

        private float SunAt(Vector3 position)
        {
            var sun = FindSun();
            SunBlocked = false;
            if (sun == null || !sun.isActiveAndEnabled || sun.intensity <= 0f)
            {
                return 0f;
            }

            if (_mask == -1)
            {
                _mask = LayerMask.GetMask("Terrain", "HighPolyCollider", "LowPolyCollider");
            }

            SunBlocked = Physics.Raycast(position, UMath.Neg(sun.transform.forward), 80f, _mask, QueryTriggerInteraction.Ignore);
            var c = sun.color;
            return SunBlocked ? 0f : sun.intensity * (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b);
        }

        private static float Sample(System.Func<float> read)
        {
            try
            {
                var v = read();
                return float.IsNaN(v) || float.IsInfinity(v) ? 0f : UMath.Max(0f, v);
            }
            catch
            {
                return 0f;
            }
        }
    }
}
