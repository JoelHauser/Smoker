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
        public float OutTime;                // seconds to die down once its source stops (gas cut, lid shut, match shaken)
        public float Light;                  // relative light strength
        public Color LightColor;
        public float LightRange;
        public float Stretch;                // how much taller a draw may pull it onto a tip (flame.py's Stretch)

        public static FlameStyle For(FlameKind kind)
        {
            switch (kind)
            {
                case FlameKind.Petrol:
                    return new FlameStyle
                    {
                        Height = 0.034f, Width = 0.0125f, CoreHeight = 0.55f, CoreWidth = 0.42f, CoreLift = 0.10f,
                        Sway = 0.0028f, SwayRate = 1.6f, Flicker = 0.14f, FlickerRate = 3.2f, Jitter = 0.03f, Lick = 0.22f,
                        Root = new Color { r = 0.30f, g = 0.38f, b = 0.95f, a = 0.45f }, Body = new Color { r = 1f, g = 0.58f, b = 0.16f, a = 0.62f },
                        Tip = new Color { r = 0.85f, g = 0.30f, b = 0.06f, a = 0.30f }, Core = new Color { r = 1f, g = 0.84f, b = 0.52f, a = 0.58f }, BlueTo = 0.10f,
                        FlareTime = 0.22f, FlareSize = 0.3f, Settle = 0.3f, OutTime = 0.16f,
                        Light = 1.05f, LightColor = new Color { r = 1f, g = 0.62f, b = 0.30f, a = 1f }, LightRange = 0.55f, Stretch = 1.06f,
                    };
                case FlameKind.Jet:
                    return new FlameStyle
                    {
                        Height = 0.026f, Width = 0.0048f, CoreHeight = 0.42f, CoreWidth = 0.55f, CoreLift = 0.04f,
                        Sway = 0.0004f, SwayRate = 9f, Flicker = 0.05f, FlickerRate = 24f, Jitter = 0.05f, Lick = 0.05f,
                        Root = new Color { r = 0.35f, g = 0.55f, b = 1f, a = 0.70f }, Body = new Color { r = 0.30f, g = 0.45f, b = 1f, a = 0.42f },
                        Tip = new Color { r = 0.95f, g = 0.50f, b = 0.25f, a = 0.16f }, Core = new Color { r = 0.75f, g = 0.88f, b = 1f, a = 0.85f }, BlueTo = 0.75f,
                        FlareTime = 0.05f, FlareSize = 0.35f, Settle = 0.08f, OutTime = 0.06f,
                        Light = 0.45f, LightColor = new Color { r = 0.72f, g = 0.78f, b = 1f, a = 1f }, LightRange = 0.35f, Stretch = 1.10f,
                    };
                case FlameKind.Match:
                    return new FlameStyle
                    {
                        Height = 0.019f, Width = 0.0095f, CoreHeight = 0.55f, CoreWidth = 0.45f, CoreLift = 0.06f,
                        Sway = 0.0016f, SwayRate = 2.6f, Flicker = 0.16f, FlickerRate = 5f, Jitter = 0.05f, Lick = 0.18f,
                        Root = new Color { r = 0.45f, g = 0.40f, b = 0.85f, a = 0.35f }, Body = new Color { r = 1f, g = 0.62f, b = 0.20f, a = 0.62f },
                        Tip = new Color { r = 0.90f, g = 0.34f, b = 0.08f, a = 0.30f }, Core = new Color { r = 1f, g = 0.90f, b = 0.62f, a = 0.80f }, BlueTo = 0.12f,
                        FlareTime = 0.3f, FlareSize = 0.85f, Settle = 0.45f, OutTime = 0.25f,
                        Light = 0.8f, LightColor = new Color { r = 1f, g = 0.64f, b = 0.32f, a = 1f }, LightRange = 0.45f, Stretch = 1.12f,
                    };
                case FlameKind.Storm:
                    return new FlameStyle
                    {
                        Height = 0.030f, Width = 0.0135f, CoreHeight = 0.65f, CoreWidth = 0.55f, CoreLift = 0.02f,
                        Sway = 0.0022f, SwayRate = 4f, Flicker = 0.26f, FlickerRate = 11f, Jitter = 0.12f, Lick = 0.25f,
                        Root = new Color { r = 1f, g = 0.80f, b = 0.55f, a = 0.75f }, Body = new Color { r = 1f, g = 0.62f, b = 0.22f, a = 0.70f },
                        Tip = new Color { r = 0.95f, g = 0.36f, b = 0.10f, a = 0.32f }, Core = new Color { r = 1f, g = 0.95f, b = 0.80f, a = 0.90f }, BlueTo = 0.02f,
                        FlareTime = 0.25f, FlareSize = 0.7f, Settle = 0.4f, OutTime = 0.3f,
                        Light = 1.25f, LightColor = new Color { r = 1f, g = 0.70f, b = 0.40f, a = 1f }, LightRange = 0.6f, Stretch = 1.06f,
                    };
                default:
                    return new FlameStyle
                    {
                        Height = 0.024f, Width = 0.0092f, CoreHeight = 0.5f, CoreWidth = 0.45f, CoreLift = 0.12f,
                        Sway = 0.0012f, SwayRate = 2.2f, Flicker = 0.08f, FlickerRate = 4f, Jitter = 0.025f, Lick = 0.12f,
                        Root = new Color { r = 0.25f, g = 0.42f, b = 1f, a = 0.60f }, Body = new Color { r = 1f, g = 0.62f, b = 0.20f, a = 0.58f },
                        Tip = new Color { r = 0.90f, g = 0.36f, b = 0.08f, a = 0.26f }, Core = new Color { r = 1f, g = 0.90f, b = 0.62f, a = 0.72f }, BlueTo = 0.18f,
                        FlareTime = 0.08f, FlareSize = 0.25f, Settle = 0.15f, OutTime = 0.1f,
                        Light = 0.9f, LightColor = new Color { r = 1f, g = 0.66f, b = 0.34f, a = 1f }, LightRange = 0.5f, Stretch = 1.14f,
                    };
            }
        }
    }

    /// <summary>A cigarette's lit end near a flame, world: Offset = tip - the flame's root, Axis = filter to tip (unit), Radius.</summary>
    internal struct FlameTip
    {
        public bool Valid;
        public Vector3 Offset, Axis;
        public float Radius;
    }

    /// <summary>The tip in the flame (flame.py's contact / bend, line for line). The ribbon is a flat sheet through the flame's root
    /// facing the eye; the cigarette comes toward the eye from its tip, so its nearer body hid the flame's upper part and only the
    /// flame under it showed ("only the very tip of the flame touches it", Joel 2026-12-05). Near a tip the flame's line bends onto the
    /// tip; the rows coming up to it widen past the cigarette's sides (at the flame's own depth: where they cross the cigarette its
    /// body hides them, so only what licks up beside the end shows, never over the paper); the rows at and just above it come
    /// forward over the coal's face (less than the radius: the paper, further back, stays in front); the flame stays bright round
    /// the tip and runs on past it. A draw (pull) pulls it harder: up to Stretch taller (the tip in the upper part, not the fading
    /// top), straighter, steadier, yellower and brighter where it meets the tobacco, with a small tug.</summary>
    internal struct FlameContact
    {
        internal const float BendFrom = 0.6f;

        public bool On;
        public float A, Draw, Stretch, STip, R, OutSide, Near;
        public Vector3 Lat, Eye;

        public static FlameContact Of(FlameStyle st, float scale, Vector3 up, Vector3 side, Vector3 eye, FlameTip tip, float pull, float t, float seed)
        {
            var c = new FlameContact();
            if (!tip.Valid)
            {
                return c;
            }

            var h0 = st.Height * scale;
            var w0 = st.Width * scale;
            var ht = UMath.Dot(tip.Offset, up);
            var lat = UMath.Sub(tip.Offset, UMath.Mul(up, ht));
            var over = 1f - FlameFx.Edge(0.7f, 1.5f, UMath.Magnitude(lat) / (w0 * 0.5f + tip.Radius));
            var inside = FlameFx.Edge(0.2f * h0, 0.4f * h0, ht) * (1f - FlameFx.Edge(1.0f * h0, 1.3f * h0, ht));
            var near = over * inside;
            if (near <= 1e-4f)
            {
                return c;
            }

            var draw = UMath.Clamp01(pull);
            var a = near * (0.5f + 0.5f * draw);
            var want = UMath.Max(1f, (ht - 0.06f * h0) / 0.6f / h0);
            var k = 1f + (UMath.Min(want, st.Stretch) - 1f) * a * draw;
            k *= 1f + 0.035f * draw * near * (FlameFx.Noise(t * 6f, seed + 51f) * 2f - 1f);
            c.On = true;
            c.Near = near;
            c.A = a;
            c.Draw = draw;
            c.Stretch = k;
            c.STip = UMath.Clamp((ht - 0.06f * h0 * k) / (h0 * k), 0.25f, 0.95f);
            c.Lat = lat;
            c.R = tip.Radius;
            c.Eye = eye;
            c.OutSide = UMath.Dot(tip.Axis, side);
            return c;
        }

        /// <summary>One row of one layer (centre, half width, colour) as the tip bends it.</summary>
        public void Bend(int layer, float s, ref Vector3 c, ref float half, ref Color col, Vector3 side)
        {
            // (2026-12-05: bent from the root, the whole body leaned in behind the cigarette's shaft and the eye lost the flame: Joel "the
            // flame seems to disappear when the shielding hand comes into position". The body stands beside the tip, the lighter aimed there
            // (Classic.flame_aside); only its upper part curls onto the coal. flame.py BEND_FROM, line for line.)
            c = UMath.Add(            // (2026-12-05: bent from the root, the whole body leaned in behind the cigarette's shaft and the eye lost the flame: Joel "the
            // flame seems to disappear when the shielding hand comes into position". The body stands beside the tip, the lighter aimed there
            // (Classic.flame_aside); only its upper part curls onto the coal. flame.py BEND_FROM, line for line.)
            c, UMath.Mul(Lat, (A * FlameFx.Edge(BendFrom * STip, STip, s))));
            if (layer == 3)
            {
                return;
            }

            var rise = FlameFx.Edge(STip - 0.32f, STip - 0.06f, s);
            var close = 1f - FlameFx.Edge(STip + 0.10f, STip + 0.34f, s);
            var cap = FlameFx.Edge(STip - 0.08f, STip + 0.02f, s) * close;
            var wide = A * UMath.Max(rise * close, cap);
            if (wide <= 0f)
            {
                return;
            }

            var want = layer == 1 ? R + 0.0022f : layer == 2 ? R * 0.9f : R + 0.0045f;
            half += UMath.Max(0f, want - half) * wide;
            c = UMath.Add(c, UMath.Add(UMath.Mul(Eye, (0.75f * R * A * cap)), UMath.Mul(side, (OutSide * R * 0.4f * A * cap))));
            if (layer == 1 || layer == 2)
            {
                var hot = A * UMath.Max(rise, cap) * (0.35f + 0.65f * Draw);
                var a0 = col.a;
                col = UMath.Lerp(col, new Color { r = 1f, g = 0.80f, b = 0.42f, a = a0 }, 0.45f * hot);
                var above = A * FlameFx.Edge(STip - 0.15f, STip, s) * (1f - FlameFx.Edge(STip + 0.18f, STip + 0.42f, s));
                col.a = UMath.Min(1f, col.a * (1f + 0.9f * above * (0.6f + 0.4f * Draw)) + 0.12f * above);
            }
        }
    }

    /// <summary>A flame, its light, the sparks of a flint wheel and the wheel's spin. The flame is a small camera-facing
    /// ribbon mesh in two layers (a soft outer envelope, a brighter inner core), 10 rows each, rebuilt every frame: its
    /// centreline sways more toward the tip, its width follows a rounded root and a soft licking tip, its colour runs
    /// root -> body -> tip through vertex colours, all moved by smooth noise (no scaling of a fixed shape). It leans
    /// away from the way it is carried, flares as it catches (each kind its own way) and goes when its Flame object does.
    /// Two point lights per flame, found by name and reused (never stacked), following the flame's brightness, no shadows:
    /// the room's, and a close one (20 cm: the palm cupped round it is 5 to 10 cm off) for the hand. SmokeEvents keeps the Flame object upright (its +z is the body's up) and calls Tick after.
    /// tools/clips/flame.py is the same flame, for previews.</summary>
    internal sealed class FlameFx
    {
        private const int Rows = 10;
        internal const int Layers = 4;        // 0 halo, 1 body, 2 core, 3 blue cup (flame.py's LAYERS)
        internal const int Verts = Rows * 2 * Layers;
        private const string HolderName = "SmokerFlameFx";
        private readonly Transform _flame, _lighter, _holder;
        private Transform _wheel;
        private readonly Light _light, _glow;
        private const float GlowRange = 0.34f, GlowStrength = 1.15f;

        // the hands' light stands off the flame toward the eye and up: at the flame itself it was 1-2 cm from the nearest finger
        // (7-10 strong there: burnt-out patches beside black ones) and lit only what faces the flame, not the side the eye sees
        private const float GlowToEye = 0.030f, GlowUp = 0.012f;

        /// <summary>The hands' light is the same for every lighter but for this much of its own strength (2026-12-02 raid log:
        /// 3.8 with the SurvL, 7-8 the disposable, 8-10 the Zibbo: "sometimes it lights the hand, sometimes not").</summary>
        internal static float Even(float light) => 1f + 0.25f * (UMath.Clamp(light, 0.4f, 1.3f) - 0.9f);

        /// <summary>The flame's energy as its lights follow it: the catch and the dying at once, the flicker mostly smoothed away
        /// (a light 3 cm from the skin that follows every lick crawls over it).</summary>
        internal static float Steady(float light, float energy, float dt) =>
            energy < 0.35f || light <= 0f ? energy : UMath.Lerp(light, 1f + (energy - 1f) * 0.45f, 1f - UMath.Exp(-dt / 0.09f));

        private float _lightEnergy;
        private readonly Renderer _ribbon;
        private readonly ParticleSystem _sparks;
        private readonly Mesh _mesh;
        private readonly Vector3[] _verts = new Vector3[Verts];
        private readonly Color[] _colors = new Color[Verts];
        private bool _wasOn;
        private static bool _nanWarned;
        private float _litAt = -10f, _outAt = -10f, _spinFrom, _spinAt = -10f, _wheelAngle;
        private Vector3 _lastPos, _lean;
        private bool _hasLast;
        private readonly float _seed = Random.Range(0f, 100f);
        private FlameStyle _style = FlameStyle.For(FlameKind.Gas);
        private FlameKind _kind = FlameKind.Gas;
        private static Camera _camera;

        private FlameFx(Transform lighter, Transform flame, Transform holder, Mesh mesh, Renderer ribbon, Light light, Light glow, ParticleSystem sparks,
            Transform wheel)
        {
            _lighter = lighter;
            _flame = flame;
            _holder = holder;
            _mesh = mesh;
            _ribbon = ribbon;
            _light = light;
            _glow = glow;
            _sparks = sparks;
            _wheel = wheel;
        }

        private static Light FindLight(Transform holder, string name)
        {
            var at = holder.Find(name);
            if (at == null)
            {
                at = new GameObject(name).transform;
                at.SetParent(holder, false);
                at.gameObject.AddComponent<Light>();
            }

            var l = at.GetComponent<Light>();
            l.type = LightType.Point;
            l.intensity = 0f;
            EngineSafe.Set("Light.bounceIntensity", () => l.bounceIntensity = 0f);
            l.shadows = LightShadows.None;
            EngineSafe.Set("Light.renderMode", () => l.renderMode = LightRenderMode.ForcePixel);
            l.enabled = false;
            return l;
        }

        /// <summary>For diagnostics: the two lights as they are now.</summary>
        public string DescribeLights() => Describe(_light) + "; " + Describe(_glow);

        private static string Describe(Light l) => l == null ? "none" :
            $"{l.name} {(l.isActiveAndEnabled ? "on" : "off")} intensity {l.intensity:0.00} range {l.range:0.00} layer {l.gameObject.layer} mask {l.cullingMask:X} at {l.transform.position:0.000}";

        /// <summary>Still drawing this lighter (the pooled hands prefab gets a new lighter after serving another item).</summary>
        public bool Serves(Transform lighter) => _lighter != null && _flame != null && _lighter == lighter;

        /// <summary>A size factor on the kind's own size (the disposable lighter's flame object carries its own scale).</summary>
        public float HeightScale = 1f;

        /// <summary>The light's strength relative to the kind's.</summary>
        public float LightScale = 1f;

        private FlameTip _tip;
        private bool _drawing, _catching;
        private float _pull;
        private float _near;

        /// <summary>How much the cigarette's tip is in the flame (last frame) and the draw's pull: for the flame capture.</summary>
        internal float Near => _near;
        internal float Pull => _pull;
        internal Transform Ribbon => _ribbon != null ? _ribbon.transform : null;
        private float _drewAt = -10f;

        /// <summary>A pause in drawing this short doesn't let the flame go (the catching draw hands over to the first lighting puff
        /// 0.05 s after the ember: the flame relaxed a fifth and tugged again, right as the cigarette caught).</summary>
        internal const float DrawHold = 0.08f;

        /// <summary>This frame's cigarette tip (world), before Tick; cleared by Tick. Without one the flame burns as it always did.</summary>
        public void Touch(Vector3 tip, Vector3 axisOut, float radius)
        {
            _tip = new FlameTip { Valid = true, Offset = tip, Axis = UMath.Normalized(axisOut), Radius = radius };
        }

        /// <summary>This frame, before Tick: drawing on the cigarette (the lighting puffs); catching: lit end not yet caught (the PMC
        /// draws to catch it while the flame is on the tip).</summary>
        public void Drawing(bool drawing, bool catching)
        {
            _drawing = drawing;
            _catching = catching;
        }

        /// <summary>The draw's pull as the flame feels it (pure, for tests): up in ~0.1 s, back in ~0.2 s.</summary>
        internal static float PullStep(float pull, bool drawing, float dt) =>
            dt <= 0f ? pull : pull + ((drawing ? 1f : 0f) - pull) * (1f - UMath.Exp(-dt / (drawing ? 0.10f : 0.20f)));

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

        /// <summary>Out this instant, nothing left to die down (the start of a new smoke).</summary>
        public void Out()
        {
            _wasOn = false;
            _outAt = -10f;
            _lightEnergy = 0f;
            _pull = 0f;
            _drewAt = -10f;
            _tip = default;
            Dark();
        }

        private void Dark()
        {
            if (_ribbon != null && _ribbon.enabled)
            {
                _ribbon.enabled = false;
            }

            if (_light != null && _light.enabled)
            {
                _light.enabled = false;       // out with the flame, never lingering (cancel, discard, pooled reuse)
                _light.intensity = 0f;
            }

            if (_glow != null && _glow.enabled)
            {
                _glow.enabled = false;
                _glow.intensity = 0f;
            }
        }

        public void SetWheel(Transform wheel) => _wheel = wheel;

        /// <summary>For a flame whose carrier is going away for good (a dropped match): its ribbon mesh is its own, free it.</summary>
        public void Dispose()
        {
            if (_mesh != null)
            {
                UnityEngine.Object.Destroy(_mesh);
            }
        }

        public static FlameFx Attach(Transform lighter, Transform flame, Material particleTemplate, Transform wheel = null)
        {
            if (lighter == null || flame == null)
            {
                return null;
            }

            // The ribbon and its light live in a holder beside the Flame object (under the lighter or match) that follows
            // the flame while it burns: the clips switch the Flame object itself off, and anything under it vanished in that
            // frame. Out here the flame can die down over its kind's OutTime first.
            var holder = lighter.Find(HolderName);
            if (holder == null)
            {
                holder = new GameObject(HolderName).transform;
                holder.SetParent(lighter, false);
                holder.gameObject.layer = flame.gameObject.layer;
            }

            var flameMat = CigaretteLook.FlameMaterial(particleTemplate);
            Mesh mesh = null;
            Renderer ribbonRenderer = null;
            if (flameMat != null)
            {
                // the bundle's cones (and anything else under the Flame object) off: the ribbon draws the flame
                foreach (var r in flame.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.enabled = false;
                }

                var ribbon = holder.Find("FlameRibbon");
                if (ribbon == null)
                {
                    ribbon = new GameObject("FlameRibbon").transform;
                    ribbon.SetParent(holder, false);
                    ribbon.gameObject.layer = flame.gameObject.layer;
                    var m = new Mesh { name = "smoker_flame_ribbon" };
                    m.MarkDynamic();
                    m.vertices = new Vector3[Verts];
                    m.colors = new Color[Verts];
                    m.uv = RibbonUv();
                    m.triangles = RibbonTriangles();
                    ribbon.gameObject.AddComponent<MeshFilter>().sharedMesh = m;
                    ribbon.gameObject.AddComponent<OwnedMeshes>().Meshes.Add(m);      // it goes with the lighter
                    var mr = ribbon.gameObject.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = flameMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                }

                mesh = ribbon.GetComponent<MeshFilter>().sharedMesh;
                ribbonRenderer = ribbon.GetComponent<MeshRenderer>();
                ribbonRenderer.enabled = false;
            }

            // Small point lights, no shadows (the cheapest that reach the hands, the cigarette and whatever is within half a
            // metre): short ranges so a dark room gets a glow round the hands and not light all over it. The close one
            // ends before the face: it is for the inside of the hand that shields the flame, which the room's alone left dull.
            // Reused across smokes (found by name), so lights never pile up.
            var light = FindLight(holder, "FlameLight");
            var glow = FindLight(holder, "FlameGlow");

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
                ParticleModules.PlayOnAwake(ps, false);
                ParticleModules.SimulationSpace(ps, ParticleSystemSimulationSpace.World);
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.25f);
                main.startSpeed = 0f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.0007f, 0.0014f);
                EngineSafe.Set("ParticleSystem.main.gravityModifier", () => main.gravityModifier = 0.5f);
                main.maxParticles = 40;
                var em = ps.emission;
                em.enabled = false;
                ParticleModules.Shape(ps, false);
                var g = new Gradient();
                // SPT 5: Gradient.SetKeys has no native function in this game build; the key setters do
                g.colorKeys = new[] { new GradientColorKey(new Color { r = 1f, g = 0.95f, b = 0.75f, a = 1f }, 0f), new GradientColorKey(new Color { r = 1f, g = 0.45f, b = 0.1f, a = 1f }, 1f) };
                g.alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) };
                ParticleModules.ColorOverLifetime(ps, g);
                var r = sparksT.GetComponent<ParticleSystemRenderer>();
                EngineSafe.Set("ParticleSystemRenderer.renderMode", () => r.renderMode = ParticleSystemRenderMode.Stretch);
                EngineSafe.Set("ParticleSystemRenderer.velocityScale", () => r.velocityScale = 0.02f);
                EngineSafe.Set("ParticleSystemRenderer.lengthScale", () => r.lengthScale = 1f);
                r.sharedMaterial = sparkMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sparksT.gameObject.SetActive(true);
            }

            if (sparksT != null)
            {
                sparks = sparksT.GetComponent<ParticleSystem>();
            }

            return new FlameFx(lighter, flame, holder, mesh, ribbonRenderer, light, glow, sparks,
                wheel != null ? wheel : lighter.Find("Model/Wheel"));
        }

        private static Vector2[] RibbonUv()
        {
            var uv = new Vector2[Verts];
            for (var layer = 0; layer < Layers; layer++)
            {
                for (var i = 0; i < Rows; i++)
                {
                    var v = i / (float)(Rows - 1);
                    uv[layer * Rows * 2 + i * 2] = new Vector2 { x = 0f, y = v };
                    uv[layer * Rows * 2 + i * 2 + 1] = new Vector2 { x = 1f, y = v };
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

            var at = UMath.Add(_wheel.position, UMath.Mul(up, 0.002f));
            var toward = UMath.Normalized(Vector3.ProjectOnPlane(UMath.Sub(_flame.position, at), up));
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            var n = Random.Range(6, 12);
            for (var i = 0; i < n; i++)
            {
                p.position = UMath.Add(at, UMath.Mul(Random.insideUnitSphere, 0.001f));
                p.velocity = UMath.Add(UMath.Add(UMath.Mul(up, Random.Range(0.2f, 0.7f)), UMath.Mul(toward, Random.Range(0.2f, 0.6f))), UMath.Mul(Random.insideUnitSphere, 0.35f));
                _sparks.Emit(p, 1);
            }
        }

        /// <summary>GLSL smoothstep(e0, e1, x): 0 below e0, 1 above e1, smooth between (flame.py's). Not Mathf.SmoothStep,
        /// which eases between its first two arguments: used here as an edge it kept every flame vertex's alpha under
        /// 0.02 and the flame never showed (2026-11-24).</summary>
        public static float Edge(float e0, float e1, float x)
        {
            var u = UMath.Clamp01((x - e0) / (e1 - e0));
            return u * u * (3f - 2f * u);
        }

        // smooth value noise, the same as tools/clips/flame.py's
        public static float Noise(float x, float seed)
        {
            var i = UMath.Floor(x);
            var f = x - i;
            var u = f * f * (3f - 2f * f);
            return UMath.Lerp(Hash(i, seed), Hash(i + 1f, seed), u);
        }

        private static float Hash(float n, float seed)
        {
            var s = UMath.Sin(n * 127.1f + seed * 311.7f) * 43758.5453f;
            return s - UMath.Floor(s);
        }

        /// <summary>How long a flame takes to bloom from the spark to its flare (a gas lighter ~0.04 s, a match ~0.12 s):
        /// short enough to read as catching, long enough not to pop on in one frame.</summary>
        public static float Rise(FlameStyle st) => UMath.Clamp(st.FlareTime * 0.45f, 0.035f, 0.12f);

        /// <summary>The flame's growth from catching: a flare to FlareSize (relative) at FlareTime, settling over Settle.</summary>
        public static float Catch(FlameStyle st, float since)
        {
            if (since < 0f) return 0f;
            var rise = Rise(st);
            if (since < rise) return UMath.Lerp(0.15f, 1f + st.FlareSize, since / rise);
            if (since < st.FlareTime) return 1f + st.FlareSize;
            var u = UMath.Clamp01((since - st.FlareTime) / UMath.Max(st.Settle, 0.01f));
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
                var u = UMath.Clamp01((t - _spinAt) / 0.18f);
                _wheelAngle = _spinFrom + 115f * (1f - (1f - u) * (1f - u));     // its top toward the case's edge
                _wheel.localRotation = Quaternion.AngleAxis(_wheelAngle, UMath.Vector3Up);
            }

            var on = _flame.gameObject.activeInHierarchy;
            if (on && !_wasOn)
            {
                _lightEnergy = 0f;
                _litAt = t;
                _outAt = -10f;
                _hasLast = false;
                _lean = UMath.Vector3Zero;
            }
            else if (!on && _wasOn)
            {
                _outAt = t;           // the source stopped: die down where it was
            }

            _wasOn = on;
            var dying = on ? 0f : UMath.Clamp01((t - _outAt) / UMath.Max(_style.OutTime, 0.01f));
            if (!on && (dying >= 1f || _holder == null || !_holder.gameObject.activeInHierarchy))
            {
                Dark();
                return;
            }

            if (on && _holder != null)
            {
                _holder.SetPositionAndRotation(_flame.position, _flame.rotation);
            }

            var root = _holder != null ? _holder : _flame;
            // lean away from the carrier's motion (the flame trails), smoothed
            var pos = _lighter.position;
            var v = _hasLast && dt > 0f ? UMath.Div((UMath.Sub(pos, _lastPos)), dt) : UMath.Vector3Zero;
            _lastPos = pos;
            _hasLast = true;
            var target = UMath.ClampMagnitude(UMath.Mul(UMath.Neg(Vector3.ProjectOnPlane(v, up)), 0.5f), 0.55f);
            _lean = UMath.Lerp(_lean, target, 1f - UMath.Exp(-dt * 10f));

            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
            }

            var toCam = _camera != null ? UMath.Sub(_camera.transform.position, root.position) : UMath.Neg(root.up);
            var tip = _tip;
            if (tip.Valid)
            {
                tip.Offset = UMath.Sub(tip.Offset, root.position);
            }

            _tip = default;
            // the catching draw only while the tip is really in this flame (last frame's measure); the lighting puffs whenever
            var drawing = on && (_drawing || _catching && _near > 0.5f);
            if (drawing)
            {
                _drewAt = t;
            }

            _pull = PullStep(_pull, on && t - _drewAt < DrawHold, dt);
            var energy = Shape(t, t - _litAt, root.forward, _lean, toCam, _verts, _colors, _style, _seed, HeightScale, dying,
                SmokerPlugin.FlameBrightness != null ? SmokerPlugin.FlameBrightness.Value : 1f, tip, _pull, out _near);
            if (_mesh != null)
            {
                // world -> the ribbon's frame (the holder's child at identity)
                var finite = true;
                var toRoot = root.worldToLocalMatrix;
                for (var i = 0; i < _verts.Length; i++)
                {
                    _verts[i] = UMath.MultiplyVector(toRoot, _verts[i]);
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
                    SmokerPlugin.Logger.LogWarning("Smoker: the flame's shape came out invalid (NaN) this frame; kept the last one");
                }

                if (_ribbon != null && !_ribbon.enabled)
                {
                    _ribbon.enabled = true;
                }
            }

            if (_light != null)
            {
                var strength = SmokerPlugin.LighterLight;
                _lightEnergy = Steady(_lightEnergy, energy, dt);
                _light.enabled = strength > 0f;
                _light.color = _style.LightColor;
                _light.range = _style.LightRange;
                _light.transform.position = UMath.Add(root.position, UMath.Mul(UMath.Mul(UMath.Mul(root.forward, _style.Height), HeightScale), 0.35f));
                _light.intensity = 0.5f * strength * LightScale * Even(_style.Light) * _lightEnergy;
                if (_glow != null)
                {
                    _glow.enabled = _light.enabled;
                    _glow.color = _style.LightColor;
                    _glow.range = GlowRange;
                    _glow.transform.position = UMath.Add(UMath.Add(_light.transform.position, UMath.Mul(UMath.Normalized(toCam), GlowToEye)), UMath.Mul(root.forward, GlowUp));
                    _glow.intensity = GlowStrength * strength * LightScale * Even(_style.Light) * _lightEnergy;
                }
            }
        }

        /// <summary>The ribbon at time t (seconds since lit: since), world offsets from the flame's root; returns the light's
        /// relative energy (1 = steady). axis: the flame's up; lean: a sideways offset per unit height; toCam: to the eye.</summary>
        public static float Shape(float t, float since, Vector3 axis, Vector3 lean, Vector3 toCam, Vector3[] verts, Color[] colors,
            FlameStyle st, float seed, float scale, float dying = 0f, float bright = 1f) =>
            Shape(t, since, axis, lean, toCam, verts, colors, st, seed, scale, dying, bright, default, 0f, out _);

        /// <summary>As above, with a cigarette tip in it (FlameContact) and the draw's pull; near: how much the tip is in the flame.</summary>
        public static float Shape(float t, float since, Vector3 axis, Vector3 lean, Vector3 toCam, Vector3[] verts, Color[] colors,
            FlameStyle st, float seed, float scale, float dying, float bright, FlameTip tip, float pull, out float near)
        {
            var grow = Catch(st, since);
            // catching: the first spark-sized flame fades in over the bloom instead of appearing at full strength;
            // going out: it sinks toward its root and fades (gas cut: fast; a match shaken out: a little longer)
            var appear = Edge(0f, Rise(st), since);
            var fall = Edge(0f, 1f, dying);
            var fade = appear * (1f - fall) * (1f - fall) * UMath.Max(0f, bright);
            grow *= 1f - 0.75f * fall;
            var flick = 1f + st.Flicker * (Noise(t * st.FlickerRate, seed) * 2f - 1f) + st.Jitter * (Noise(t * st.FlickerRate * 3.7f, seed + 7f) * 2f - 1f);
            var h = st.Height * scale * UMath.Min(grow, 1f + st.FlareSize * 0.5f) * flick;
            var w = st.Width * scale * UMath.Lerp(1f, grow, 0.6f) * (1f + 0.4f * st.Jitter * (Noise(t * 13f, seed + 3f) * 2f - 1f));
            var up = UMath.Normalized((UMath.Add(UMath.Normalized(axis), lean)));
            var side = UMath.Cross(up, toCam);
            side = UMath.SqrMagnitude(side) > 1e-10f ? UMath.Normalized(side) : UMath.Normalized(UMath.Cross(up, UMath.Vector3Right));
            var eye = UMath.SqrMagnitude(toCam) > 1e-12f ? UMath.Normalized(toCam) : UMath.Vector3Zero;
            var ct = FlameContact.Of(st, scale, up, side, eye, tip, pull, t, seed);
            near = ct.Near;
            if (ct.On)
            {
                h *= ct.Stretch;
            }

            var steady = ct.On ? 1f - 0.6f * ct.A * ct.Draw : 1f;      // a draw pulls the flame straight
            var flare = UMath.Clamp01((grow - 1f) / UMath.Max(st.FlareSize, 0.01f));
            // Four layers, additive (flame.py's shape, line for line): a faint wide halo in the light's colour; the luminous
            // body, faded in a little above the nozzle so the blue shows under it, yellow-orange deepening to an orange
            // licking tip; a warm core (not white); a blue bowl round the root. A brightness ripple runs up the body.
            var cup = UMath.Clamp(st.BlueTo * 1.4f, 0.25f, 0.95f);
            var ripple = UMath.Min(0.45f, st.Flicker * 1.6f);
            for (var layer = 0; layer < Layers; layer++)
            {
                for (var i = 0; i < Rows; i++)
                {
                    var s = i / (float)(Rows - 1);
                    var lick = 1f + st.Lick * s * s * (Noise(t * st.FlickerRate * 1.9f - s * 3f, seed + 11f) * 2f - 1f);
                    var sway = st.Sway * scale * steady * UMath.Pow(s, 1.6f) * ((Noise(t * st.SwayRate - s * 1.7f, seed + 21f) * 2f - 1f)
                                                                     + 0.5f * (Noise(t * st.SwayRate * 2.9f - s * 4f, seed + 29f) * 2f - 1f));
                    // a teardrop: a rounded root, widest a third of the way up, full shoulders, a soft point (Max: float
                    // rounding left -8e-8 at the top row and Pow gave NaN)
                    var taper = s < 0.32f ? UMath.Sin(s / 0.32f * Mathf.PI * 0.5f) * 0.7f + 0.3f : UMath.Pow(UMath.Max(0f, 1f - (s - 0.32f) / 0.68f), 0.8f);
                    var wave = 1f + ripple * (Noise(t * st.FlickerRate * 1.3f - s * 4.5f, seed + 41f) * 2f - 1f);
                    float half;
                    Vector3 c;
                    Color col;
                    if (layer == 0)
                    {
                        var arch = UMath.Sin(s * Mathf.PI);
                        half = w * 1.7f * (0.55f + 0.45f * arch);
                        col = st.LightColor;
                        col.a = 0.07f * st.Light * arch;
                        c = UMath.Add(UMath.Mul(up, (-h * 0.12f + h * 1.5f * s)), UMath.Mul(side, (sway * 0.5f)));
                    }
                    else if (layer == 1)
                    {
                        half = w * 0.5f * taper * lick;
                        col = s < cup ? UMath.Lerp(st.Root, st.Body, Edge(0f, 1f, s / cup)) : UMath.Lerp(st.Body, st.Tip, Edge(0f, 1f, (s - cup) / (1f - cup)));
                        col.a *= (1f - Edge(0.72f, 1f, s)) * Edge(cup * 0.2f, cup * 0.9f, s) * wave;
                        c = UMath.Add(UMath.Mul(up, (h * 0.06f + h * s * lick)), UMath.Mul(side, sway));
                    }
                    else if (layer == 2)
                    {
                        half = w * st.CoreWidth * 0.5f * taper;
                        col = UMath.Lerp(st.Core, st.Body, 0.25f);
                        col.a *= 0.7f * (1f - Edge(0.5f, 1f, s)) * Edge(0f, 0.2f, s) * wave;
                        c = UMath.Add(UMath.Mul(up, (h * UMath.Max(st.CoreLift, cup * 0.55f) + h * st.CoreHeight * s)), UMath.Mul(side, sway));
                    }
                    else
                    {
                        // a bowl round the body's root: narrow at the nozzle, opening up, fading into the body
                        half = w * 0.5f * (0.25f + 0.85f * UMath.Sin(UMath.Min(1f, s / 0.7f) * Mathf.PI * 0.5f));
                        col = st.Root;
                        col.a *= 0.6f * Edge(0.02f, 0.12f, st.BlueTo) * (1f - Edge(0.35f, 1f, s)) * Edge(0f, 0.1f, s);
                        c = UMath.Add(UMath.Mul(up, (h * cup * s)), UMath.Mul(side, (sway * 0.3f)));
                    }

                    if (ct.On)
                    {
                        ct.Bend(layer, s, ref c, ref half, ref col, side);
                    }

                    if (layer == 1 || layer == 2)
                    {
                        // a flare burns a little whiter and brighter
                        col = UMath.Lerp(col, new Color { r = 1f, g = 0.88f, b = 0.62f, a = UMath.Min(1f, col.a * 1.15f) }, flare * 0.3f);
                    }

                    col.a *= fade;
                    var k = layer * Rows * 2 + i * 2;
                    verts[k] = UMath.Sub(c, UMath.Mul(side, half));
                    verts[k + 1] = UMath.Add(c, UMath.Mul(side, half));
                    colors[k] = col;
                    colors[k + 1] = col;
                }
            }

            return UMath.Clamp(flick * UMath.Lerp(1f, grow, 0.7f) * appear * (1f - fall) * (ct.On ? 1f + 0.08f * ct.A * ct.Draw : 1f), 0f, 2.2f);
        }
    }
}
