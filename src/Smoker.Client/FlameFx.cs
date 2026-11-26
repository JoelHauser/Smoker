using UnityEngine;

namespace Smoker.Client
{
    /// <summary>What burns: each kind has its own flame (FlameStyle), and tools/clips/flame.py draws the same one offline.</summary>
    internal enum FlameKind
    {
        Gas,        // the disposable lighter: a small steady butane flame, blue at the root
        Petrol,     // the Zibbo's wick: taller, lazier, yellower, its tip licking
        Jet,        // the SurvL's stormproof jet: a narrow roaring blue cone with a bright inner cone
        Match,      // a match: flares as the head catches, settles to a small flame
        Storm,      // a storm match: fierce and sputtering while the coat burns
    }

    /// <summary>A flame's shape, colours and motion. Sizes in metres; colours linear 0..1 (rgb brightness, a opacity).</summary>
    internal sealed class FlameStyle
    {
        public float Height, Width, CoreHeight, CoreWidth, CoreLift;
        public float Sway, SwayRate, Flicker, FlickerRate, Jitter, Lick;
        public Color Root, Body, Tip, Core;
        public float BlueTo;                 // how far up the root colour reaches (fraction of the height)
        public float FlareTime, FlareSize, Settle;
        public float Light;                  // relative light strength
        public Color LightColor;
        public float LightRange;

        public static FlameStyle For(FlameKind kind)
        {
            switch (kind)
            {
                case FlameKind.Petrol:
                    return new FlameStyle
                    {
                        Height = 0.034f, Width = 0.0125f, CoreHeight = 0.55f, CoreWidth = 0.42f, CoreLift = 0.10f,
                        Sway = 0.0028f, SwayRate = 1.6f, Flicker = 0.14f, FlickerRate = 3.2f, Jitter = 0.03f, Lick = 0.22f,
                        Root = new Color(0.30f, 0.38f, 0.95f, 0.45f), Body = new Color(1f, 0.58f, 0.16f, 0.62f),
                        Tip = new Color(0.85f, 0.30f, 0.06f, 0.30f), Core = new Color(1f, 0.84f, 0.52f, 0.58f), BlueTo = 0.10f,
                        FlareTime = 0.22f, FlareSize = 0.3f, Settle = 0.3f,
                        Light = 1.05f, LightColor = new Color(1f, 0.62f, 0.30f), LightRange = 0.55f,
                    };
                case FlameKind.Jet:
                    return new FlameStyle
                    {
                        Height = 0.026f, Width = 0.0048f, CoreHeight = 0.42f, CoreWidth = 0.55f, CoreLift = 0.04f,
                        Sway = 0.0004f, SwayRate = 9f, Flicker = 0.05f, FlickerRate = 24f, Jitter = 0.05f, Lick = 0.05f,
                        Root = new Color(0.35f, 0.55f, 1f, 0.70f), Body = new Color(0.30f, 0.45f, 1f, 0.42f),
                        Tip = new Color(0.95f, 0.50f, 0.25f, 0.16f), Core = new Color(0.75f, 0.88f, 1f, 0.85f), BlueTo = 0.75f,
                        FlareTime = 0.05f, FlareSize = 0.35f, Settle = 0.08f,
                        Light = 0.45f, LightColor = new Color(0.72f, 0.78f, 1f), LightRange = 0.35f,
                    };
                case FlameKind.Match:
                    return new FlameStyle
                    {
                        Height = 0.019f, Width = 0.0095f, CoreHeight = 0.55f, CoreWidth = 0.45f, CoreLift = 0.06f,
                        Sway = 0.0016f, SwayRate = 2.6f, Flicker = 0.16f, FlickerRate = 5f, Jitter = 0.05f, Lick = 0.18f,
                        Root = new Color(0.45f, 0.40f, 0.85f, 0.35f), Body = new Color(1f, 0.62f, 0.20f, 0.62f),
                        Tip = new Color(0.90f, 0.34f, 0.08f, 0.30f), Core = new Color(1f, 0.90f, 0.62f, 0.80f), BlueTo = 0.12f,
                        FlareTime = 0.3f, FlareSize = 0.85f, Settle = 0.45f,
                        Light = 0.8f, LightColor = new Color(1f, 0.64f, 0.32f), LightRange = 0.45f,
                    };
                case FlameKind.Storm:
                    return new FlameStyle
                    {
                        Height = 0.030f, Width = 0.0135f, CoreHeight = 0.65f, CoreWidth = 0.55f, CoreLift = 0.02f,
                        Sway = 0.0022f, SwayRate = 4f, Flicker = 0.26f, FlickerRate = 11f, Jitter = 0.12f, Lick = 0.25f,
                        Root = new Color(1f, 0.80f, 0.55f, 0.75f), Body = new Color(1f, 0.62f, 0.22f, 0.70f),
                        Tip = new Color(0.95f, 0.36f, 0.10f, 0.32f), Core = new Color(1f, 0.95f, 0.80f, 0.90f), BlueTo = 0.02f,
                        FlareTime = 0.25f, FlareSize = 0.7f, Settle = 0.4f,
                        Light = 1.25f, LightColor = new Color(1f, 0.70f, 0.40f), LightRange = 0.6f,
                    };
                default:
                    return new FlameStyle
                    {
                        Height = 0.024f, Width = 0.0092f, CoreHeight = 0.5f, CoreWidth = 0.45f, CoreLift = 0.12f,
                        Sway = 0.0012f, SwayRate = 2.2f, Flicker = 0.08f, FlickerRate = 4f, Jitter = 0.025f, Lick = 0.12f,
                        Root = new Color(0.25f, 0.42f, 1f, 0.60f), Body = new Color(1f, 0.62f, 0.20f, 0.58f),
                        Tip = new Color(0.90f, 0.36f, 0.08f, 0.26f), Core = new Color(1f, 0.90f, 0.62f, 0.72f), BlueTo = 0.18f,
                        FlareTime = 0.08f, FlareSize = 0.25f, Settle = 0.15f,
                        Light = 0.9f, LightColor = new Color(1f, 0.66f, 0.34f), LightRange = 0.5f,
                    };
            }
        }
    }

    /// <summary>A flame, its light, the sparks of a flint wheel and the wheel's spin. The flame is a small camera-facing
    /// ribbon mesh in two layers (a soft outer envelope, a brighter inner core), 10 rows each, rebuilt every frame: its
    /// centreline sways more toward the tip, its width follows a rounded root and a soft licking tip, its colour runs
    /// root -> body -> tip through vertex colours, all moved by smooth noise (no scaling of a fixed shape). It leans
    /// away from the way it is carried, flares as it catches (each kind its own way) and goes when its Flame object does.
    /// One point light per flame, found by name and reused (never stacked), following the flame's brightness; no
    /// shadows. SmokeEvents keeps the Flame object upright (its +z is the body's up) and calls Tick after.
    /// tools/clips/flame.py is the same flame, for previews.</summary>
    internal sealed class FlameFx
    {
        private const int Rows = 10;
        internal const int Layers = 4;        // 0 halo, 1 body, 2 core, 3 blue cup (flame.py's LAYERS)
        internal const int Verts = Rows * 2 * Layers;
        private readonly Transform _flame, _lighter;
        private Transform _wheel;
        private readonly Light _light;
        private readonly ParticleSystem _sparks;
        private readonly Mesh _mesh;
        private readonly Vector3[] _verts = new Vector3[Verts];
        private readonly Color[] _colors = new Color[Verts];
        private bool _wasOn;
        private static bool _nanWarned;
        private float _litAt = -10f, _spinFrom, _spinAt = -10f, _wheelAngle;
        private Vector3 _lastPos, _lean;
        private bool _hasLast;
        private readonly float _seed = Random.Range(0f, 100f);
        private FlameStyle _style = FlameStyle.For(FlameKind.Gas);
        private FlameKind _kind = FlameKind.Gas;
        private static Camera _camera;

        private FlameFx(Transform lighter, Transform flame, Mesh mesh, Light light, ParticleSystem sparks, Transform wheel)
        {
            _lighter = lighter;
            _flame = flame;
            _mesh = mesh;
            _light = light;
            _sparks = sparks;
            _wheel = wheel;
        }

        /// <summary>Still drawing this lighter (the pooled hands prefab gets a new lighter after serving another item).</summary>
        public bool Serves(Transform lighter) => _lighter != null && _flame != null && _lighter == lighter;

        /// <summary>A size factor on the kind's own size (the disposable lighter's flame object carries its own scale).</summary>
        public float HeightScale = 1f;

        /// <summary>The light's strength relative to the kind's.</summary>
        public float LightScale = 1f;

        /// <summary>The clip turns the wheel itself (a SmokerTimeline Wheel.ry channel): Strike only throws the sparks.</summary>
        public bool WheelDriven;

        public FlameKind Kind
        {
            get => _kind;
            set
            {
                _kind = value;
                _style = FlameStyle.For(value);
            }
        }

        public void SetWheel(Transform wheel) => _wheel = wheel;

        public static FlameFx Attach(Transform lighter, Transform flame, Material particleTemplate, Transform wheel = null)
        {
            if (lighter == null || flame == null)
            {
                return null;
            }

            var flameMat = CigaretteLook.FlameMaterial(particleTemplate);
            Mesh mesh = null;
            if (flameMat != null)
            {
                // the bundle's cones and any old flame card off, the ribbon on
                foreach (var r in flame.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.name != "FlameRibbon")
                    {
                        r.enabled = false;
                    }
                }

                var ribbon = flame.Find("FlameRibbon");
                if (ribbon == null)
                {
                    ribbon = new GameObject("FlameRibbon").transform;
                    ribbon.SetParent(flame, false);
                    ribbon.gameObject.layer = flame.gameObject.layer;
                    var m = new Mesh { name = "smoker_flame_ribbon" };
                    m.MarkDynamic();
                    m.vertices = new Vector3[Verts];
                    m.colors = new Color[Verts];
                    m.uv = RibbonUv();
                    m.triangles = RibbonTriangles();
                    ribbon.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
                    var mr = ribbon.gameObject.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = flameMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                }

                mesh = ribbon.GetComponent<MeshFilter>().sharedMesh;
            }

            var lightT = flame.Find("FlameLight");
            if (lightT == null)
            {
                lightT = new GameObject("FlameLight").transform;
                lightT.SetParent(flame, false);
                lightT.gameObject.AddComponent<Light>();
            }

            // One small point light, no shadows (the cheapest light that reaches the hands, the cigarette and whatever is
            // within half a metre): a short range so a dark room gets a glow round the hands and not light all over it.
            // Reused across smokes (found by name), so lights never pile up.
            var l = lightT.GetComponent<Light>();
            l.type = LightType.Point;
            l.intensity = 0f;
            l.bounceIntensity = 0f;
            l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            l.enabled = false;

            ParticleSystem sparks = null;
            var sparkMat = CigaretteLook.SparkMaterial(particleTemplate);
            var sparksT = lighter.Find("Sparks");
            if (sparksT == null && sparkMat != null)
            {
                sparksT = new GameObject("Sparks").transform;
                sparksT.SetParent(lighter, false);
                sparksT.gameObject.layer = lighter.gameObject.layer;
                sparksT.gameObject.SetActive(false);
                var ps = sparksT.gameObject.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.0007f, 0.0014f);
                main.gravityModifier = 0.5f;
                main.maxParticles = 40;
                var em = ps.emission;
                em.enabled = false;
                var sh = ps.shape;
                sh.enabled = false;
                var col = ps.colorOverLifetime;
                col.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.75f), 0f), new GradientColorKey(new Color(1f, 0.45f, 0.1f), 1f) },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
                var r = sparksT.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.02f;
                r.lengthScale = 1f;
                r.sharedMaterial = sparkMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sparksT.gameObject.SetActive(true);
            }

            if (sparksT != null)
            {
                sparks = sparksT.GetComponent<ParticleSystem>();
            }

            return new FlameFx(lighter, flame, mesh, lightT.GetComponent<Light>(), sparks, wheel != null ? wheel : lighter.Find("Model/Wheel"));
        }

        private static Vector2[] RibbonUv()
        {
            var uv = new Vector2[Verts];
            for (var layer = 0; layer < Layers; layer++)
            {
                for (var i = 0; i < Rows; i++)
                {
                    var v = i / (float)(Rows - 1);
                    uv[layer * Rows * 2 + i * 2] = new Vector2(0f, v);
                    uv[layer * Rows * 2 + i * 2 + 1] = new Vector2(1f, v);
                }
            }

            return uv;
        }

        private static int[] RibbonTriangles()
        {
            var t = new int[Layers * (Rows - 1) * 6];
            var k = 0;
            for (var layer = 0; layer < Layers; layer++)
            {
                var b = layer * Rows * 2;
                for (var i = 0; i < Rows - 1; i++)
                {
                    int a0 = b + i * 2, a1 = a0 + 1, c0 = a0 + 2, c1 = a0 + 3;
                    t[k++] = a0; t[k++] = c0; t[k++] = a1;
                    t[k++] = a1; t[k++] = c0; t[k++] = c1;
                }
            }

            return t;
        }

        /// <summary>A strike of the wheel (clip event): sparks off the flint toward the wick; the wheel turns (unless the
        /// clip turns it).</summary>
        public void Strike(Vector3 up)
        {
            if (!WheelDriven)
            {
                _spinFrom = _wheelAngle;
                _spinAt = Time.time;
            }

            if (_sparks == null || _wheel == null)
            {
                return;
            }

            var at = _wheel.position + up * 0.002f;
            var toward = Vector3.ProjectOnPlane(_flame.position - at, up).normalized;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            var n = Random.Range(6, 12);
            for (var i = 0; i < n; i++)
            {
                p.position = at + Random.insideUnitSphere * 0.001f;
                p.velocity = up * Random.Range(0.2f, 0.7f) + toward * Random.Range(0.2f, 0.6f) + Random.insideUnitSphere * 0.35f;
                _sparks.Emit(p, 1);
            }
        }

        /// <summary>GLSL smoothstep(e0, e1, x): 0 below e0, 1 above e1, smooth between (flame.py's). Not Mathf.SmoothStep,
        /// which eases between its first two arguments: used here as an edge it kept every flame vertex's alpha under
        /// 0.02 and the flame never showed (2026-11-24).</summary>
        public static float Edge(float e0, float e1, float x)
        {
            var u = Mathf.Clamp01((x - e0) / (e1 - e0));
            return u * u * (3f - 2f * u);
        }

        // smooth value noise, the same as tools/clips/flame.py's
        public static float Noise(float x, float seed)
        {
            var i = Mathf.Floor(x);
            var f = x - i;
            var u = f * f * (3f - 2f * f);
            return Mathf.Lerp(Hash(i, seed), Hash(i + 1f, seed), u);
        }

        private static float Hash(float n, float seed)
        {
            var s = Mathf.Sin(n * 127.1f + seed * 311.7f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        /// <summary>The flame's growth from catching: a flare to FlareSize (relative) at FlareTime, settling over Settle.</summary>
        public static float Catch(FlameStyle st, float since)
        {
            if (since < 0f) return 0f;
            var rise = Mathf.Min(st.FlareTime * 0.35f, 0.05f);
            if (since < rise) return Mathf.Lerp(0.15f, 1f + st.FlareSize, since / rise);
            if (since < st.FlareTime) return 1f + st.FlareSize;
            var u = Mathf.Clamp01((since - st.FlareTime) / Mathf.Max(st.Settle, 0.01f));
            return 1f + st.FlareSize * (1f - u * u * (3f - 2f * u));
        }

        /// <summary>Per frame, after the flame has been turned upright (SmokeEvents.LateUpdate).</summary>
        public void Tick(Vector3 up)
        {
            var t = Time.time;
            var dt = Time.deltaTime;
            if (_wheel != null && !WheelDriven)
            {
                // a quick third of a turn per strike, easing off
                var u = Mathf.Clamp01((t - _spinAt) / 0.18f);
                _wheelAngle = _spinFrom + 115f * (1f - (1f - u) * (1f - u));     // its top toward the case's edge
                _wheel.localRotation = Quaternion.AngleAxis(_wheelAngle, Vector3.up);
            }

            var on = _flame.gameObject.activeInHierarchy;
            if (on && !_wasOn)
            {
                _litAt = t;
                _hasLast = false;
                _lean = Vector3.zero;
            }

            _wasOn = on;
            if (!on)
            {
                if (_light != null && _light.enabled)
                {
                    _light.enabled = false;       // out with the flame, never lingering (cancel, discard, pooled reuse)
                    _light.intensity = 0f;
                }

                return;
            }

            // lean away from the carrier's motion (the flame trails), smoothed
            var pos = _lighter.position;
            var v = _hasLast && dt > 0f ? (pos - _lastPos) / dt : Vector3.zero;
            _lastPos = pos;
            _hasLast = true;
            var target = Vector3.ClampMagnitude(-Vector3.ProjectOnPlane(v, up) * 0.5f, 0.55f);
            _lean = Vector3.Lerp(_lean, target, 1f - Mathf.Exp(-dt * 10f));

            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
            }

            var toCam = _camera != null ? _camera.transform.position - _flame.position : -_flame.up;
            var energy = Shape(t, t - _litAt, _flame.forward, _lean, toCam, _verts, _colors, _style, _seed, HeightScale);
            if (_mesh != null)
            {
                // world -> the flame's local frame (the renderer is its child at identity)
                var finite = true;
                for (var i = 0; i < _verts.Length; i++)
                {
                    _verts[i] = _flame.InverseTransformPoint(_flame.position + _verts[i]);
                    finite &= !(float.IsNaN(_verts[i].x) || float.IsNaN(_verts[i].y) || float.IsNaN(_verts[i].z) ||
                                float.IsInfinity(_verts[i].x) || float.IsInfinity(_verts[i].y) || float.IsInfinity(_verts[i].z));
                }

                // one NaN vertex and Unity drops the whole mesh (2026-11-24: the flame never showed); keep last frame's
                if (finite)
                {
                    _mesh.vertices = _verts;
                    _mesh.colors = _colors;
                    _mesh.RecalculateBounds();
                }
                else if (!_nanWarned)
                {
                    _nanWarned = true;
                    SmokerPlugin.Log.LogWarning("Smoker: the flame's shape came out invalid (NaN) this frame; kept the last one");
                }
            }

            if (_light != null)
            {
                var strength = SmokerPlugin.LighterLight;
                _light.enabled = strength > 0f;
                _light.color = _style.LightColor;
                _light.range = _style.LightRange;
                _light.transform.position = _flame.position + _flame.forward * _style.Height * HeightScale * 0.35f;
                _light.intensity = 0.85f * strength * LightScale * _style.Light * energy;
            }
        }

        /// <summary>The ribbon at time t (seconds since lit: since), world offsets from the flame's root; returns the light's
        /// relative energy (1 = steady). axis: the flame's up; lean: a sideways offset per unit height; toCam: to the eye.</summary>
        public static float Shape(float t, float since, Vector3 axis, Vector3 lean, Vector3 toCam, Vector3[] verts, Color[] colors,
            FlameStyle st, float seed, float scale)
        {
            var grow = Catch(st, since);
            var flick = 1f + st.Flicker * (Noise(t * st.FlickerRate, seed) * 2f - 1f) + st.Jitter * (Noise(t * st.FlickerRate * 3.7f, seed + 7f) * 2f - 1f);
            var h = st.Height * scale * Mathf.Min(grow, 1f + st.FlareSize * 0.5f) * flick;
            var w = st.Width * scale * Mathf.Lerp(1f, grow, 0.6f) * (1f + 0.4f * st.Jitter * (Noise(t * 13f, seed + 3f) * 2f - 1f));
            var up = (axis.normalized + lean).normalized;
            var side = Vector3.Cross(up, toCam);
            side = side.sqrMagnitude > 1e-10f ? side.normalized : Vector3.Cross(up, Vector3.right).normalized;
            var flare = Mathf.Clamp01((grow - 1f) / Mathf.Max(st.FlareSize, 0.01f));
            // Four layers, additive (flame.py's shape, line for line): a faint wide halo in the light's colour; the luminous
            // body, faded in a little above the nozzle so the blue shows under it, yellow-orange deepening to an orange
            // licking tip; a warm core (not white); a blue bowl round the root. A brightness ripple runs up the body.
            var cup = Mathf.Clamp(st.BlueTo * 1.4f, 0.25f, 0.95f);
            var ripple = Mathf.Min(0.45f, st.Flicker * 1.6f);
            for (var layer = 0; layer < Layers; layer++)
            {
                for (var i = 0; i < Rows; i++)
                {
                    var s = i / (float)(Rows - 1);
                    var lick = 1f + st.Lick * s * s * (Noise(t * st.FlickerRate * 1.9f - s * 3f, seed + 11f) * 2f - 1f);
                    var sway = st.Sway * scale * Mathf.Pow(s, 1.6f) * ((Noise(t * st.SwayRate - s * 1.7f, seed + 21f) * 2f - 1f)
                                                                     + 0.5f * (Noise(t * st.SwayRate * 2.9f - s * 4f, seed + 29f) * 2f - 1f));
                    // a teardrop: a rounded root, widest a third of the way up, full shoulders, a soft point (Max: float
                    // rounding left -8e-8 at the top row and Pow gave NaN)
                    var taper = s < 0.32f ? Mathf.Sin(s / 0.32f * Mathf.PI * 0.5f) * 0.7f + 0.3f : Mathf.Pow(Mathf.Max(0f, 1f - (s - 0.32f) / 0.68f), 0.8f);
                    var wave = 1f + ripple * (Noise(t * st.FlickerRate * 1.3f - s * 4.5f, seed + 41f) * 2f - 1f);
                    float half;
                    Vector3 c;
                    Color col;
                    if (layer == 0)
                    {
                        var arch = Mathf.Sin(s * Mathf.PI);
                        half = w * 1.7f * (0.55f + 0.45f * arch);
                        col = st.LightColor;
                        col.a = 0.07f * st.Light * arch;
                        c = up * (-h * 0.12f + h * 1.5f * s) + side * (sway * 0.5f);
                    }
                    else if (layer == 1)
                    {
                        half = w * 0.5f * taper * lick;
                        col = s < cup ? Color.Lerp(st.Root, st.Body, Edge(0f, 1f, s / cup)) : Color.Lerp(st.Body, st.Tip, Edge(0f, 1f, (s - cup) / (1f - cup)));
                        col.a *= (1f - Edge(0.72f, 1f, s)) * Edge(cup * 0.2f, cup * 0.9f, s) * wave;
                        c = up * (h * 0.06f + h * s * lick) + side * sway;
                    }
                    else if (layer == 2)
                    {
                        half = w * st.CoreWidth * 0.5f * taper;
                        col = Color.Lerp(st.Core, st.Body, 0.25f);
                        col.a *= 0.7f * (1f - Edge(0.5f, 1f, s)) * Edge(0f, 0.2f, s) * wave;
                        c = up * (h * Mathf.Max(st.CoreLift, cup * 0.55f) + h * st.CoreHeight * s) + side * sway;
                    }
                    else
                    {
                        // a bowl round the body's root: narrow at the nozzle, opening up, fading into the body
                        half = w * 0.5f * (0.25f + 0.85f * Mathf.Sin(Mathf.Min(1f, s / 0.7f) * Mathf.PI * 0.5f));
                        col = st.Root;
                        col.a *= 0.6f * Edge(0.02f, 0.12f, st.BlueTo) * (1f - Edge(0.35f, 1f, s)) * Edge(0f, 0.1f, s);
                        c = up * (h * cup * s) + side * (sway * 0.3f);
                    }

                    if (layer == 1 || layer == 2)
                    {
                        // a flare burns a little whiter and brighter
                        col = Color.Lerp(col, new Color(1f, 0.88f, 0.62f, Mathf.Min(1f, col.a * 1.15f)), flare * 0.3f);
                    }

                    var k = layer * Rows * 2 + i * 2;
                    verts[k] = c - side * half;
                    verts[k + 1] = c + side * half;
                    colors[k] = col;
                    colors[k + 1] = col;
                }
            }

            return Mathf.Clamp(flick * Mathf.Lerp(1f, grow, 0.7f), 0f, 2.2f);
        }
    }
}
