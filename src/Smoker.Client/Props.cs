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


    /// <summary>The discarded cigarette: a world-space copy released on the clip's SmokerRelease frame. It leaves with
    /// the speed and spin measured over the frames the clip carried it in the air (each discard's own launch), so the
    /// path continues the gesture exactly; lands on terrain/high-poly collision and smoulders a while, smoking
    /// from its tip, then goes out.</summary>
    internal sealed class ThrownCigarette : MonoBehaviour
    {
        private const int MaxAlive = 6;
        private const float Smoulder = 25f;
        private const float Gone = 40f;
        private static readonly Queue<ThrownCigarette> Alive = new Queue<ThrownCigarette>();
        private static int _mask = -1;

        /// <summary>The point a flying cigarette turns about (m from the filter end): style_classic.flick's PIV.</summary>
        internal const float FlightPivot = 0.042f;

        private Vector3 _velocity;        // of that point
        private Vector3 _spin;            // world angular velocity, deg/s
        private float _bornAt;
        private float _landedAt = -1f;
        private float _startY;
        private GameObject _ember;
        private Renderer _ash;
        private Vector3 _tip;
        private CigaretteSmoke _smoke;
        private bool _out;

        /// <summary>lead: seconds between the pose `held` still has and the frame about to be drawn. A clip event runs before
        /// its frame's pose is written and this copy's first Update comes a frame later, so without it the cigarette hung
        /// still in the air for one frame at the handoff.</summary>
        public static void Throw(Transform held, Vector3 velocity, Vector3 spinDegrees, Vector3 tipLocal, Material smoke, float lead = 0f)
        {
            if (held == null)
            {
                return;
            }

            if (_mask == -1)
            {
                _mask = LayerMask.GetMask("Terrain", "HighPolyCollider");
            }

            var copy = Instantiate(held.gameObject, TrueLength.DrawnPosition(held), TrueLength.DrawnRotation(held));
            copy.name = "SmokerThrownCigarette";
            copy.transform.localScale = TrueLength.CigaretteScale;
            // the char, ash and coal exactly as they left the hand (property blocks don't come with Instantiate)
            CigaretteBurn.CopyLook(held, copy.transform);
            // out in the world it casts a shadow like any dropped thing (in the hand it doesn't); the coal and its glow don't
            foreach (var r in copy.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == "Paper" || r.name == "Filter")
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
            }

            copy.SetActive(true);

            var thrown = copy.AddComponent<ThrownCigarette>();
            // the flight the clip animated: each discard carries the cigarette a few frames in the air on its own launch
            // (the hand's speed plus that gesture's finger push and spin, tools/clips style_classic DISCARD_PUSH), and the
            // copy goes on from the speed and spin measured over those frames. (Every toss used to get the same push: the
            // measured speed x1.5 plus a random push, lift and spin.)
            thrown._velocity = Vector3.ClampMagnitude(velocity, 8f);
            thrown._spin = Vector3.ClampMagnitude(spinDegrees, 2000f);
            lead = Mathf.Clamp(lead, 0f, 0.05f);
            if (lead > 0f)
            {
                var pivot = copy.transform.TransformPoint(new Vector3(0f, 0f, FlightPivot));
                var turn = Quaternion.AngleAxis(thrown._spin.magnitude * lead, thrown._spin.normalized);
                var arm = copy.transform.position - pivot;
                copy.transform.SetPositionAndRotation(pivot + thrown._velocity * lead + Physics.gravity * (0.5f * lead * lead) + turn * arm,
                    turn * copy.transform.rotation);
                thrown._velocity += Physics.gravity * lead;
            }

            thrown._bornAt = Time.time;
            thrown._startY = held.position.y;
            var ember = copy.transform.Find("Ember");
            thrown._ember = ember != null ? ember.gameObject : null;
            thrown._ash = copy.transform.Find("Ash")?.GetComponent<Renderer>();
            thrown._tip = tipLocal;
            thrown._smoke = CigaretteSmoke.Create("SmokerThrownSmoke", smoke);

            Alive.Enqueue(thrown);
            while (Alive.Count > MaxAlive)
            {
                var old = Alive.Dequeue();
                if (old != null)
                {
                    Destroy(old.gameObject);
                }
            }
        }

        private void OnDestroy() => _smoke?.Retire(3.5f);

        /// <summary>Within sight of a butt's thin strand: up to six of them smoulder 25 s, each a full plume.</summary>
        private bool NearCamera()
        {
            var cam = Camera.main;
            return cam == null || (cam.transform.position - transform.position).sqrMagnitude < 15f * 15f;
        }

        private void Update()
        {
            if (!Singleton<GameWorld>.Instantiated)
            {
                Destroy(gameObject);
                return;
            }

            var now = Time.time;
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            var lit = !_out && _ember != null && _ember.activeInHierarchy;
            if (_smoke != null && lit && !NearCamera())
            {
                _smoke.Break();         // too far off to see the strand: what is out fades, no more is made
            }
            else if (_smoke != null && lit)
            {
                var tip = transform.TransformPoint(_tip);
                // smouldering on the ground: a thinner strand than in the hand, thinning further as it dies down
                var dying = _landedAt >= 0f ? Mathf.Clamp01(1f - (now - _landedAt) / Smoulder) : 1f;
                _smoke.Feed(tip, _landedAt >= 0f ? Vector3.zero : _velocity, dt, _landedAt >= 0f ? 30f : 24f,
                    _landedAt >= 0f ? 0.5f + 0.4f * dying : 0.6f);
            }

            if (_landedAt >= 0f)
            {
                if (!_out && now - _landedAt > Smoulder)
                {
                    _out = true;
                    if (_ember != null)
                    {
                        _ember.SetActive(false);
                    }

                    if (_ash != null)
                    {
                        var block = new MaterialPropertyBlock();
                        _ash.GetPropertyBlock(block);
                        block.SetColor("_EmissionColor", Color.black);
                        _ash.SetPropertyBlock(block);
                    }
                }

                if (now - _landedAt > Gone)
                {
                    Destroy(gameObject);
                }

                return;
            }

            _velocity += Physics.gravity * dt;
            _velocity *= 1f - 0.25f * dt;
            // it flies and turns about the point its speed was measured at (its middle): turned about the filter's end, the
            // middle swung round that at the spin's rate, off the path the clip had shown
            var from = transform.TransformPoint(new Vector3(0f, 0f, FlightPivot));
            var step = _velocity * dt;
            if (Physics.Raycast(from, step.normalized, out var hit, step.magnitude + 0.01f, _mask, QueryTriggerInteraction.Ignore))
            {
                Land(hit);
                return;
            }

            var offset = transform.position - from;
            var spun = _spin.sqrMagnitude > 1e-4f ? Quaternion.AngleAxis(_spin.magnitude * dt, _spin.normalized) : Quaternion.identity;
            transform.SetPositionAndRotation(from + step + spun * offset, spun * transform.rotation);

            _spin *= 1f - 0.6f * dt;
            if (now - _bornAt > 10f || transform.position.y < _startY - 50f)
            {
                Destroy(gameObject);
            }
        }

        private void Land(RaycastHit hit)
        {
            _landedAt = Time.time;
            var along = Vector3.ProjectOnPlane(transform.forward, hit.normal);
            if (along.sqrMagnitude < 1e-4f)
            {
                along = Vector3.ProjectOnPlane(_velocity, hit.normal);
            }

            if (along.sqrMagnitude < 1e-6f)
            {
                along = Vector3.ProjectOnPlane(transform.right, hit.normal);      // upright and straight down: any way it falls
            }

            // the cigarette's long axis is its local +Z; lay it on the surface, paper radius (3.9 mm) above it
            transform.SetPositionAndRotation(hit.point + hit.normal * 0.004f, Quaternion.LookRotation(along.normalized, hit.normal));
            _smoke?.Break();
        }
    }

    /// <summary>A dropped match: falls with the hand's motion, tumbles, lands and lies there. A storm match (or a match
    /// dropped mid-light) keeps burning a few seconds, its flame upright and alive (its own FlameFx: the copy used to
    /// carry a frozen snapshot of the held flame's ribbon), then dies down; gone after 20 s. Copies of the held match,
    /// so it looks exactly as it did in the fingers (char included).</summary>
    internal sealed class FallingMatch : MonoBehaviour
    {
        private const int MaxAlive = 6;
        private static readonly Queue<FallingMatch> Alive = new Queue<FallingMatch>();
        private static int _mask = -1;
        private Vector3 _velocity, _spin;
        private float _bornAt, _landedAt = -1f, _burnUntil;
        private Transform _flame;
        private FlameFx _fx;

        public static void Drop(Transform held, Vector3 velocity, bool burning, float burnSeconds, FlameKind kind = FlameKind.Match)
        {
            if (held == null)
            {
                return;
            }

            if (_mask == -1)
            {
                _mask = LayerMask.GetMask("Terrain", "HighPolyCollider");
            }

            var copy = Instantiate(held.gameObject, held.position, held.rotation);
            copy.name = "SmokerDroppedMatch";
            copy.transform.localScale = held.lossyScale;      // (the match: no correction of its own to undo)
            // the held flame's holder came along with its shared, still-animated mesh: this match gets its own
            var copiedFx = copy.transform.Find("SmokerFlameFx");
            if (copiedFx != null)
            {
                copiedFx.name = "SmokerFlameFxCopy";
                copiedFx.gameObject.SetActive(false);
                Destroy(copiedFx.gameObject);
            }

            var src = (held.Find("MatchG") ?? held.Find("Match"))?.GetComponent<Renderer>();
            var dst = (copy.transform.Find("MatchG") ?? copy.transform.Find("Match"))?.GetComponent<Renderer>();
            if (src != null && dst != null)
            {
                var block = new MaterialPropertyBlock();
                for (var i = 0; i < Mathf.Min(src.sharedMaterials.Length, dst.sharedMaterials.Length); i++)
                {
                    src.GetPropertyBlock(block, i);
                    dst.SetPropertyBlock(block, i);
                }
            }

            copy.SetActive(true);
            var m = copy.AddComponent<FallingMatch>();
            m._velocity = Vector3.ClampMagnitude(velocity, 3f) * 0.6f + Random.insideUnitSphere * 0.1f;
            m._spin = Random.insideUnitSphere * 400f;
            m._bornAt = Time.time;
            m._flame = copy.transform.Find("Flame");
            m._burnUntil = burning ? Time.time + burnSeconds : -1f;
            if (m._flame != null)
            {
                m._flame.gameObject.SetActive(burning);
                if (burning)
                {
                    try
                    {
                        // the flame material already exists (the held match made it): no template needed
                        m._fx = FlameFx.Attach(copy.transform, m._flame, null, null);
                        if (m._fx != null)
                        {
                            m._fx.Kind = kind;
                            m._fx.LightScale = 0.6f;
                        }
                    }
                    catch (System.Exception ex)
                    {
                        m._fx = null;
                        SmokerPlugin.Log.LogWarning($"Smoker: the dropped match's flame stays plain: {ex.Message}");
                    }
                }
            }

            Alive.Enqueue(m);
            while (Alive.Count > MaxAlive)
            {
                var old = Alive.Dequeue();
                if (old != null)
                {
                    Destroy(old.gameObject);
                }
            }
        }

        private void OnDestroy() => _fx?.Dispose();

        private void Update()
        {
            if (!Singleton<GameWorld>.Instantiated || Time.time - _bornAt > 20f)
            {
                Destroy(gameObject);
                return;
            }

            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_flame != null && _flame.gameObject.activeSelf)
            {
                if (Time.time >= _burnUntil)
                {
                    _flame.gameObject.SetActive(false);       // FlameFx dies it down from here
                }
                else
                {
                    _flame.rotation = Quaternion.LookRotation(Vector3.up, Mathf.Abs(transform.forward.y) < 0.95f ? transform.forward : transform.up);
                    if (_fx != null)
                    {
                        // the last second and a half it burns lower as the stick runs out
                        _fx.HeightScale = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((_burnUntil - Time.time) / 1.5f));
                    }
                }
            }

            _fx?.Tick(Vector3.up);

            if (_landedAt >= 0f)
            {
                return;
            }

            _velocity += Physics.gravity * dt;
            _velocity *= 1f - 0.4f * dt;
            var step = _velocity * dt;
            if (Physics.Raycast(transform.position, step.normalized, out var hit, step.magnitude + 0.01f, _mask, QueryTriggerInteraction.Ignore))
            {
                _landedAt = Time.time;
                var along = Vector3.ProjectOnPlane(transform.forward, hit.normal);
                if (along.sqrMagnitude < 1e-4f)
                {
                    along = Vector3.ProjectOnPlane(Random.onUnitSphere, hit.normal);
                }

                transform.SetPositionAndRotation(hit.point + hit.normal * 0.0015f, Quaternion.LookRotation(along.normalized, hit.normal));
                return;
            }

            transform.position += step;
            transform.rotation = Quaternion.AngleAxis(_spin.magnitude * dt, _spin.normalized) * transform.rotation;
        }
    }

    /// <summary>A piece of ash knocked off the tip: falls, tumbles, and is gone on landing or after a second.</summary>
    internal sealed class FallingAsh : MonoBehaviour
    {
        private Vector3 _velocity;
        private Vector3 _spin;
        private float _bornAt;
        private static int _mask = -1;

        public static void Drop(Transform ash, Vector3 handVelocity)
        {
            if (ash == null || !ash.gameObject.activeInHierarchy)
            {
                return;
            }

            if (_mask == -1)
            {
                _mask = LayerMask.GetMask("Terrain", "HighPolyCollider");
            }

            var cig = ash.parent;
            var turned = cig != null ? TrueLength.DrawnRotation(cig) : Quaternion.identity;
            var at = cig != null ? TrueLength.DrawnPosition(cig) + turned * Vector3.Scale(TrueLength.CigaretteScale, ash.localPosition) : ash.position;
            var copy = Instantiate(ash.gameObject, at, cig != null ? turned * ash.localRotation : TrueLength.Live(ash));
            copy.name = "SmokerAshFlake";
            // its own size and place, the hands' squash out of it
            copy.transform.localScale = Vector3.Scale(TrueLength.CigaretteScale, ash.localScale);
            var r = copy.GetComponent<Renderer>();
            if (r != null)
            {
                // its own tone and stretch of the map, gone cold
                var block = new MaterialPropertyBlock();
                ash.GetComponent<Renderer>()?.GetPropertyBlock(block);
                block.SetColor("_EmissionColor", Color.black);
                r.SetPropertyBlock(block);
            }

            var f = copy.AddComponent<FallingAsh>();
            f._velocity = Vector3.ClampMagnitude(handVelocity, 1f) * 0.6f + Vector3.down * 0.15f + Random.insideUnitSphere * 0.08f;
            f._spin = Random.insideUnitSphere * 500f;
            f._bornAt = Time.time;
        }

        private void Update()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.05f);
            _velocity += Physics.gravity * (0.6f * dt);           // ash is light: drag holds it back
            _velocity *= 1f - 1.5f * dt;
            var step = _velocity * dt;
            if (Time.time - _bornAt > 1.2f ||
                Physics.Raycast(transform.position, step.normalized, step.magnitude + 0.005f, _mask, QueryTriggerInteraction.Ignore))
            {
                Destroy(gameObject);
                return;
            }

            transform.position += step;
            transform.rotation = Quaternion.AngleAxis(_spin.magnitude * dt, _spin.normalized) * transform.rotation;
        }
    }
}

namespace Smoker.Client
{
    /// <summary>The held cigarette burning down: the paper shortens from the lit end (the filter, band and the
    /// fingers' contact on the filter never move); the scorched band, the coal ring and the ash follow the burn line;
    /// the ash builds from about a millimetre and breaks off when tapped; the coal glows, and glows through the cracks
    /// at the base of the ash, brighter while drawing. Nothing burnt shows before the light (cut tobacco in the open
    /// end). Owned by SmokeEvents, not a component on the cigarette, so the thrown copy keeps the burnt state but not
    /// the burning.</summary>
    internal sealed class CigaretteBurn
    {
        // prefab layout along the cigarette (+Z from the filter end), metres
        internal const float PaperStart = PropLayout.PaperStart;
        private const float PaperLength = PropLayout.PaperLength;
        public const float PaperEnd = PropLayout.PaperEnd;
        private const float ScorchHalf = 0.00125f;
        private const float AshLength = PropLayout.AshLength;
        private const float SmokeOffset = 0.0004f;
        private static readonly int MainTexSt = Shader.PropertyToID("_MainTex_ST");
        private static readonly int BumpMapSt = Shader.PropertyToID("_BumpMap_ST");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        // this cigarette's own burn, chosen once at Reset and only developed smoothly after that
        private float _ashFresh = 0.35f;        // ash right after the light, in AshLength
        private float _ashGrowth = 2.2f;        // ash gained per unit burnt
        private float _breakAt;                 // ash (in AshLength) at which it drops off by itself if never tapped
        private int _ashVariant;
        private float _canoeMax, _canoe;        // uneven burn: the burn line tilts (deg) toward one side between drags
        private Vector3 _canoeAxis = Vector3.right;
        private float _droopMax;                // a long ash bends toward the ground (deg at full length)
        private Vector3 _down = Vector3.down;   // the ground's direction in the cigarette's frame, smoothed
        private float _droop;
        private float _emberBase, _emberSeed, _emberU, _scorchU, _scorchV, _ashU, _ashTone;
        private readonly Quaternion _scorchRot, _emberRot, _ashRot;

        /// <summary>The tip (the end of the ash, or the paper end before the light) in the cigarette's frame: where
        /// smoke starts. Off the axis when the ash droops.</summary>
        public Vector3 TipLocal { get; private set; } = new Vector3(0f, 0f, PaperEnd);
        // Burnt by the end of the smoke: the burning end stays 1.2 cm clear of the fingers. Since the 2026-11-27 V grip
        // refit they hold it up to 3.4 cm from the filter end (the paper starts at 2.82 cm): 0.64 of the paper (was 0.85
        // with the fingers at 2.36 cm) leaves a 4.6 cm butt.
        public const float MaxBurn = 0.64f;

        private readonly Transform _cigarette, _paper, _scorch, _ash, _ember, _smokePoint, _tobacco, _template;
        private readonly Vector3 _paperScale, _ashScale;
        private readonly Renderer _emberRenderer, _ashRenderer, _scorchRenderer, _paperRenderer;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly List<(Transform Part, Vector3 Position, Quaternion Rotation, Vector3 Scale, bool Active)> _baseline =
            new List<(Transform, Vector3, Quaternion, Vector3, bool)>();
        private readonly Vector3 _rootScale;
        private EmberResponse _coal;
        private float _ashFrom;
        private bool _everLit;
        private float _litTime;                  // seconds burning so far

        public float Burnt { get; private set; }

        /// <summary>Local z of the tip (the end of the ash, or the paper end before the light): where smoke starts.</summary>
        public float TipZ { get; private set; } = PaperEnd;

        /// <summary>The held cigarette is reused for every smoke (it stays under the pooled hands prefab), so
        /// its parts' live scales are whatever the last smoke left: the paper shortened, the ash grown. Every
        /// size here comes from the template instead; taking them from the live parts compounded each
        /// smoke (paper x(1 - burnt), ash x(1 + 2.2 burnt): a gap behind the filter and an ever longer ash).</summary>
        private CigaretteBurn(Transform cigarette, Transform template)
        {
            _cigarette = cigarette;
            _template = template;
            _paper = cigarette.Find("Paper");
            _scorch = cigarette.Find("Scorch");
            _ash = cigarette.Find("Ash");
            _ember = cigarette.Find("Ember");
            _smokePoint = cigarette.Find("SmokePoint");
            _tobacco = cigarette.Find("Tobacco");
            _rootScale = template.localScale;
            foreach (Transform part in template)
            {
                var live = cigarette.Find(part.name);
                if (live != null)
                {
                    _baseline.Add((live, part.localPosition, part.localRotation, part.localScale, part.gameObject.activeSelf));
                }
            }

            _paperScale = template.Find("Paper")?.localScale ?? Vector3.one;
            _ashScale = template.Find("Ash")?.localScale ?? Vector3.one;
            _scorchRot = template.Find("Scorch")?.localRotation ?? Quaternion.identity;
            _emberRot = template.Find("Ember")?.localRotation ?? Quaternion.identity;
            _ashRot = template.Find("Ash")?.localRotation ?? Quaternion.identity;
            _emberRenderer = _ember != null ? _ember.GetComponent<Renderer>() : null;
            _ashRenderer = _ash != null ? _ash.GetComponent<Renderer>() : null;
            _scorchRenderer = _scorch != null ? _scorch.GetComponent<Renderer>() : null;
            _paperRenderer = _paper != null ? _paper.GetComponent<Renderer>() : null;
        }

        public static CigaretteBurn For(Transform cigarette, Transform template) =>
            cigarette != null && template != null && cigarette.Find("Paper") != null ? new CigaretteBurn(cigarette, template) : null;

        /// <summary>This burn carried over onto a copy of the cigarette (armed smoking: the copy leaves the hands prefab
        /// for the lips): the same paper burnt, ash, its break point and shape, canoe, droop, coal and char, so nothing
        /// about the cigarette changes at the hand-over. The copy's parts were copied with it (Instantiate); Apply
        /// re-lays the property blocks on its renderers.</summary>
        public CigaretteBurn MoveTo(Transform copy)
        {
            var b = For(copy, _template);
            if (b == null)
            {
                return null;
            }

            b._ashFresh = _ashFresh;
            b._ashGrowth = _ashGrowth;
            b._breakAt = _breakAt;
            b._ashVariant = _ashVariant;
            b._canoeMax = _canoeMax;
            b._canoe = _canoe;
            b._canoeAxis = _canoeAxis;
            b._droopMax = _droopMax;
            b._down = _down;
            b._droop = _droop;
            b._emberBase = _emberBase;
            b._emberSeed = _emberSeed;
            b._emberU = _emberU;
            b._scorchU = _scorchU;
            b._scorchV = _scorchV;
            b._ashU = _ashU;
            b._ashTone = _ashTone;
            b._turn = _turn;
            b._coal = _coal;
            b._ashFrom = _ashFrom;
            b._everLit = _everLit;
            b._litTime = _litTime;
            b.Burnt = Burnt;
            b.TipZ = TipZ;
            b.TipLocal = TipLocal;
            b.Apply();
            return b;
        }

        private float _turn;                // the print, round the cigarette (the golden stamp faces where it was authored to)

        /// <summary>A fresh cigarette: every part back to the template's local pose, scale and active state, the
        /// root to the template's scale, unburnt and unlit.</summary>
        public void Reset(uint seed, bool golden)
        {
            _cigarette.localScale = _rootScale;
            TrueLength.CigaretteScale = _rootScale;
            _litTime = 0f;
            foreach (var (part, position, rotation, scale, active) in _baseline)
            {
                part.localPosition = position;
                part.localRotation = rotation;
                part.localScale = scale;
                part.gameObject.SetActive(active);
            }

            Burnt = 0f;
            _coal.Reset();
            _ashFrom = 0f;
            _everLit = false;

            var random = Random.state;
            Random.InitState((int)seed);
            // this cigarette's look, the same every time it is the one being smoked: how its ash builds and breaks, how unevenly it burns, its coal and char
            _ashFresh = Random.Range(0.25f, 0.45f);
            _ashGrowth = Random.Range(1.8f, 2.7f);
            _breakAt = Random.Range(1.7f, 3.0f);
            _ashVariant = Random.Range(0, CigaretteArt.AshVariants);
            _canoeMax = Random.value < 0.35f ? Random.Range(0.5f, 1.5f) : Random.Range(2.5f, 5f);
            _canoe = 0f;
            var phi = Random.Range(0f, Mathf.PI * 2f);
            _canoeAxis = new Vector3(Mathf.Cos(phi), Mathf.Sin(phi), 0f);
            _droopMax = Random.Range(2f, 7f);
            _droop = 0f;
            _emberBase = Random.Range(0.55f, 0.9f);
            _emberSeed = Random.Range(0f, 100f);
            _emberU = Random.value;
            _scorchU = Random.value;
            _scorchV = Random.Range(-0.08f, 0.08f);
            _ashU = Random.value;
            _ashTone = Random.Range(0.86f, 1.1f);
            var squeeze = Random.Range(0.975f, 1f);
            var warm = Random.Range(0f, 0.022f);
            var level = Random.Range(0.975f, 1f);
            _turn = golden ? 0f : Random.Range(-0.045f, 0.045f);
            var tip = Random.Range(0f, 360f);
            var tobacco = Random.Range(0.82f, 1.08f);
            Random.state = random;

            // the filter squeezed out of round by a tenth of a millimetre at most: the fingers' hold on it doesn't change
            foreach (var part in new[] { "Filter", "FilterStain", "Band" })
            {
                var t = _cigarette.Find(part);
                if (t != null)
                {
                    t.localScale = new Vector3(t.localScale.x, t.localScale.y * (part == "Band" ? 1f : squeeze), t.localScale.z);
                }
            }

            var plain = golden ? Color.white : new Color(level, level * (1f - warm * 0.4f), level * (1f - warm), 1f);
            Tint("Paper", plain, _turn);
            Tint("Filter", golden ? Color.white : new Color(level, level, level, 1f), _turn);
            Tint("Tobacco", new Color(tobacco, tobacco, tobacco, 1f), 0f);
            if (_tobacco != null)
            {
                _tobacco.localRotation = Quaternion.AngleAxis(tip, Vector3.forward);
            }

            SetAshMesh();
            Apply();
        }

        /// <summary>Over whatever the part's shared material says, on this cigarette alone (the copies it becomes take it along).</summary>
        private void Tint(string part, Color colour, float turn)
        {
            var r = _cigarette.Find(part)?.GetComponent<Renderer>();
            if (r == null)
            {
                return;
            }

            _block.Clear();
            var own = r.sharedMaterial != null && r.sharedMaterial.HasProperty(ColorId) ? r.sharedMaterial.GetColor(ColorId) : Color.white;
            _block.SetColor(ColorId, own * colour);
            _block.SetVector(MainTexSt, new Vector4(1f, 1f, turn, 0f));
            _block.SetVector(BumpMapSt, new Vector4(1f, 1f, turn, 0f));
            r.SetPropertyBlock(_block);
        }

        private void SetAshMesh()
        {
            var filter = _ash != null ? _ash.GetComponent<MeshFilter>() : null;
            if (filter != null)
            {
                filter.sharedMesh = CigaretteLook.AshMesh(_ashVariant);
            }
        }

        /// <summary>The ash came off (tapped or fell): the next one grows from a stub with a different shape and its own
        /// breaking length.</summary>
        private void NewAsh()
        {
            _ashFrom = Burnt;
            _ashVariant = (_ashVariant + Random.Range(1, CigaretteArt.AshVariants)) % CigaretteArt.AshVariants;
            _breakAt = Random.Range(1.7f, 3.0f);
            _ashU = Random.value;
            _droop = 0f;
            SetAshMesh();
        }

        private float AshUnits => _ashFresh + _ashGrowth * Mathf.Max(0f, Burnt - _ashFrom);

        /// <summary>Debug: the parts' live sizes, to compare consecutive smokes.</summary>
        public string Describe() =>
            $"root local {_cigarette.localScale:F3} lossy {_cigarette.lossyScale:F3}, paper {(_paper != null ? _paper.localScale.z : -1f):F3} " +
            $"(prefab {_paperScale.z:F3}), ash {(_ash != null ? _ash.localScale.z : -1f):F3} (prefab {_ashScale.z:F3}), " +
            $"ember {(_ember != null && _ember.gameObject.activeSelf ? "on" : "off")}, burnt {Burnt:F2}";

        /// <summary>Burns down with the smoke (BurnPace): the length left depends on the share of the smoke that has passed, not
        /// on its duration; drags run a little ahead.</summary>
        public void Update(float dt, bool lit, bool drawing, float secondsLeft, Vector3 handVelocity, bool lighting = false)
        {
            _everLit |= lit;
            if (lit && secondsLeft > 0f && dt > 0f)
            {
                _litTime += dt;
                Burnt = BurnPace.Next(Burnt, MaxBurn, dt, drawing, _litTime, secondsLeft);
            }

            // a drag flares the coal (air pulled through it) and it cools off slowly: EmberResponse's two smooth stages
            _coal.Step(lit && drawing, dt, lighting ? EmberResponse.LightingCoolTau : EmberResponse.CoolTau);
            if (lit && dt > 0f)
            {
                // left alone the burn runs ahead on one side; a drag pulls the whole coal round and evens it out
                _canoe = drawing
                    ? Mathf.MoveTowards(_canoe, _canoeMax * 0.25f, dt * 2.5f)
                    : Mathf.MoveTowards(_canoe, _canoeMax, dt * 0.35f);

                // a long ash bends toward the ground (the ground's direction smoothed, so turning the hand eases it round)
                var down = _cigarette.InverseTransformDirection(Vector3.down);
                down.z = 0f;
                if (down.sqrMagnitude > 1e-6f)
                {
                    _down = Vector3.Slerp(_down, down.normalized, 1f - Mathf.Exp(-dt * 3f));
                }

                var bend = _droopMax * Mathf.SmoothStep(0f, 1f, (AshUnits - 1.2f) / 2.5f);
                _droop = Mathf.MoveTowards(_droop, bend, dt * 4f);

                // never tapped: it drops off by itself once long enough (not mid-drag: the lips would be on it)
                if (!drawing && Burnt - _ashFrom > 0.08f && AshUnits >= _breakAt)
                {
                    FallingAsh.Drop(_ash, handVelocity);
                    NewAsh();
                }
            }

            Apply();
        }

        /// <summary>The ash taps off (clip event): what has built up since the last tap falls, a stub stays.</summary>
        public void TapAsh(Vector3 handVelocity)
        {
            if (!_everLit || Burnt - _ashFrom < 0.08f)
            {
                return;
            }

            FallingAsh.Drop(_ash, handVelocity);
            NewAsh();
            Apply();
        }

        /// <summary>The look (property blocks: char, ash, coal) onto another copy of this cigarette's parts, by name:
        /// the thrown cigarette keeps exactly the burn it left the hand with.</summary>
        public static void CopyLook(Transform from, Transform to)
        {
            if (from == null || to == null)
            {
                return;
            }

            var block = new MaterialPropertyBlock();
            foreach (Transform part in from)
            {
                var r = part.GetComponent<Renderer>();
                var other = to.Find(part.name)?.GetComponent<Renderer>();
                if (r == null || other == null || !r.HasPropertyBlock())
                {
                    continue;
                }

                r.GetPropertyBlock(block);
                other.SetPropertyBlock(block);
            }
        }

        private void Apply()
        {
            var paper = PaperLength * (1f - Burnt);
            var end = PaperStart + paper;
            if (_paper != null)
            {
                _paper.localPosition = new Vector3(0f, 0f, PaperStart + paper * 0.5f);
                _paper.localScale = new Vector3(_paperScale.x, _paperScale.y, _paperScale.z * (1f - Burnt));
            }

            if (_tobacco != null)
            {
                _tobacco.localPosition = new Vector3(0f, 0f, end);
            }

            if (_scorch != null)
            {
                _scorch.localPosition = new Vector3(0f, 0f, end + ScorchHalf);
            }

            var ash = AshLength * AshUnits;
            var ashStart = end + 2f * ScorchHalf;
            // the burn line tilts with the uneven burn (char, coal and the ash's base together); the ash bends at its
            // base toward the ground on top of that
            var canoe = Quaternion.AngleAxis(_everLit ? _canoe : 0f, _canoeAxis);
            var bendAxis = Vector3.Cross(Vector3.forward, _down);
            var tilt = canoe * (bendAxis.sqrMagnitude > 1e-6f ? Quaternion.AngleAxis(_droop, bendAxis.normalized) : Quaternion.identity);
            var basePoint = new Vector3(0f, 0f, ashStart);
            if (_ash != null)
            {
                _ash.localPosition = basePoint + tilt * new Vector3(0f, 0f, ash * 0.5f);
                _ash.localRotation = tilt * _ashRot;
                _ash.localScale = new Vector3(_ashScale.x, _ashScale.y, _ashScale.z * ash / AshLength);
            }

            if (_scorch != null)
            {
                _scorch.localRotation = canoe * _scorchRot;
            }

            // the coal sits on the burn line, where paper becomes ash
            if (_ember != null)
            {
                _ember.localPosition = basePoint;
                _ember.localRotation = canoe * _emberRot;
            }

            TipLocal = _everLit ? basePoint + tilt * new Vector3(0f, 0f, ash + SmokeOffset) : new Vector3(0f, 0f, end);
            TipZ = TipLocal.z;
            if (_smokePoint != null)
            {
                _smokePoint.localPosition = TipLocal;
            }

            if (_scorchRenderer != null)
            {
                _scorchRenderer.enabled = _everLit;
                _scorchRenderer.GetPropertyBlock(_block);
                // the char line's irregular edge creeps round as it burns, never jumping
                _block.SetVector(MainTexSt, new Vector4(1f, 1f, _scorchU + Burnt * 0.3f, _scorchV));
                _scorchRenderer.SetPropertyBlock(_block);
            }

            // the paper is shortened by scaling it: crop its texture to match (v from the filter joint) instead of squashing
            // it, so the print, the seam and the laid lines keep their size as it burns
            if (_paperRenderer != null)
            {
                _paperRenderer.GetPropertyBlock(_block);
                _block.SetVector(MainTexSt, new Vector4(1f, 1f - Burnt, _turn, 0f));
                // the golden paper's engraving is in its normal map: the game's shader may tile that on its own
                _block.SetVector(BumpMapSt, new Vector4(1f, 1f - Burnt, _turn, 0f));
                _paperRenderer.SetPropertyBlock(_block);
            }

            var glow = _coal.Glow;
            var brightness = SmokerPlugin.EmberBrightness != null ? SmokerPlugin.EmberBrightness.Value : 1f;
            var t = Time.time;
            if (_ashRenderer != null)
            {
                _ashRenderer.enabled = _everLit;
                _ashRenderer.GetPropertyBlock(_block);
                // the cracks at the base of the ash glow through on a drag
                _block.SetColor(EmissionId, Color.white * ((0.06f + 2.6f * glow) * brightness));
                _block.SetColor(ColorId, new Color(_ashTone, _ashTone, _ashTone * 0.98f, 1f));
                _block.SetVector(MainTexSt, new Vector4(1f, 1f, _ashU, 0f));
                _ashRenderer.SetPropertyBlock(_block);
            }

            if (_emberRenderer != null)
            {
                // the coal's own slow breathing (a few % either way), on top of the glow of a drag
                var breathe = 1f + 0.28f * (Mathf.PerlinNoise(_emberSeed, t * 0.45f) - 0.5f);
                // while drawn on it flickers as the air pulls through, and its colour warms from red-orange to orange-
                // yellow: a drag reads as the coal flaring, not a red lamp getting brighter
                var flicker = 1f + 0.22f * glow * (Mathf.PerlinNoise(_emberSeed + 5f, t * 9f) - 0.5f);
                var warm = new Color(1f, Mathf.Lerp(1f, 1.35f, glow), Mathf.Lerp(1f, 1.6f, glow), 1f);
                _emberRenderer.GetPropertyBlock(_block);
                _block.SetColor(EmissionId, warm * (EmberResponse.Emission(_emberBase, glow, brightness) * breathe * flicker));
                _block.SetVector(MainTexSt, new Vector4(1f, 1f, _emberU + Burnt * 0.6f, 0f));
                _emberRenderer.SetPropertyBlock(_block);
            }
        }
    }
}
