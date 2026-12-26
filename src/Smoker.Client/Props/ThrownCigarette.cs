using System.Collections.Generic;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The discarded cigarette: a world-space copy made on the frame the fingers let go, exactly as it was held (place,
    /// turn, length, burn, brand), going on from the gesture's launch. CigaretteFlight moves it (fixed steps, its own
    /// contact with terrain and high-poly collision); it smoulders a while, smoking from its tip, then goes out. It has no collider
    /// and no rigidbody: the player, the weapon and the hands can't push it.</summary>
    internal sealed class ThrownCigarette : MonoBehaviour
    {
        public ThrownCigarette(System.IntPtr pointer) : base(pointer) { }

        private const int MaxAlive = 6;
        private const float Smoulder = 25f;
        private const float Gone = 40f;
        private static readonly Queue<ThrownCigarette> Alive = new Queue<ThrownCigarette>();
        private static int _mask = -1;

        /// <summary>Where the hand's speed is measured on it (m from the filter end): style_classic.flick's PIV.</summary>
        internal const float FlightPivot = 0.042f;

        private CigaretteFlight _flight;
        private float _middle;            // of what is left of it (m from the filter end)
        private float _bornAt;
        private float _landedAt = -1f;
        private float _startY;
        private GameObject _ember;
        private Renderer _ash;
        private Vector3 _tip;
        private CigaretteSmoke _smoke;
        private bool _out;

        /// <summary>From the filter end to the middle of what is left of a cigarette whose lit end is at tipLocal.</summary>
        internal static float Middle(Vector3 tipLocal, float longest = PropLayout.TipZ) => UMath.Clamp(tipLocal.z, 0.03f, longest) * 0.5f;

        /// <summary>velocity: of its middle (Middle), world. lead: seconds between the pose `held` still has and the frame about to be
        /// drawn. A clip event runs before its frame's pose is written and this copy's first Update comes a frame later, so
        /// without it the cigarette hung still in the air for one frame at the handoff. lit: false keeps an ember the clip has
        /// just switched on from lighting one that never caught. eye: the camera, so a hand poked through a wall doesn't let it
        /// go on the far side.</summary>
        /// <summary>The copy the last Throw made (debug measures: ArmedSmoke's discard check).</summary>
        public static Transform Latest;

        public static void Throw(Transform held, Vector3 velocity, Vector3 spinDegrees, Vector3 tipLocal, Material smoke, float lead = 0f,
            bool lit = true, Transform eye = null)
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
            BurnTip.Freeze(copy.transform);             // its burnt end exactly as it left the hand
            // out in the world it casts a shadow like any dropped thing (in the hand it doesn't); the coal and its glow don't
            foreach (var r in copy.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name == "Paper" || r.name == "Filter" || r.name == "Head")
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                }
            }

            copy.SetActive(true);

            var thrown = copy.AddComponent<ThrownCigarette>();
            Latest = copy.transform;
            var kind = Smokable.Of(held);
            thrown._middle = Middle(tipLocal, kind.Length);
            var start = UMath.Add(copy.transform.position, copy.transform.rotation * new Vector3 { x = 0f, y = 0f, z = thrown._middle });
            if (eye != null && World.Line(eye.position, start, out var wall, out var away) &&
                UMath.Dot(UMath.Sub(start, eye.position), away) < 0f)
            {
                start = UMath.Add(wall, UMath.Mul(away, (kind.Radius + 0.002f)));
            }

            thrown._flight = new CigaretteFlight(start, copy.transform.rotation, thrown._middle * 2f, velocity, spinDegrees, kind.Radius);
            thrown._flight.Advance(UMath.Clamp(lead, 0f, 0.05f), World);
            thrown.Place();
            thrown._skipFrame = Time.frameCount;
            _count++;
            if (SmokerPlugin.DebugLog.Value)
            {
                var v = thrown._flight.Velocity;
                SmokerPlugin.Logger.LogInfo($"Smoker: thrown #{_count} at {start.ToString("F3")}, {UMath.Magnitude(v):0.00} m/s {v.ToString("F2")}, " +
                    $"{UMath.Magnitude(spinDegrees):0} deg/s {spinDegrees.ToString("F0")}, {thrown._middle * 200f:0.0} cm left, {(lit ? "lit" : "unlit")}, lead {lead * 1000f:0} ms");
            }

            thrown._bornAt = Time.time;
            thrown._startY = held.position.y;
            TipGlow.TrackCopy(held, copy.transform);
            var ember = copy.transform.Find("Ember");
            thrown._ember = ember != null ? ember.gameObject : null;
            if (!lit && thrown._ember != null)
            {
                thrown._ember.SetActive(false);
            }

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
            return cam == null || UMath.SqrMagnitude((UMath.Sub(cam.transform.position, transform.position))) < 15f * 15f;
        }

        private void Update()
        {
            if (!Singleton<GameWorld>.Instantiated)
            {
                Destroy(gameObject);
                return;
            }

            var now = Time.time;
            var dt = UMath.Min(Time.deltaTime, 0.05f);
            Move();
            var lit = !_out && _ember != null && _ember.activeInHierarchy;
            if (_smoke != null && lit && !NearCamera())
            {
                _smoke.Break();         // too far off to see the strand: what is out fades, no more is made
            }
            else if (_smoke != null && lit)
            {
                var tip = transform.TransformPoint(_tip);
                // smouldering on the ground: a thinner strand than in the hand, thinning further as it dies down
                var dying = _landedAt >= 0f ? UMath.Clamp01(1f - (now - _landedAt) / Smoulder) : 1f;
                _smoke.Feed(tip, _flight.Resting ? UMath.Vector3Zero : _flight.Velocity, dt, _landedAt >= 0f ? 30f : 24f,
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
                        block.SetColor("_EmissionColor", UMath.ColorBlack);
                        _ash.SetPropertyBlock(block);
                    }
                }

                if (now - _landedAt > Gone)
                {
                    Destroy(gameObject);
                }

                return;
            }

            if (now - _bornAt > 10f || transform.position.y < _startY - 50f)
            {
                Destroy(gameObject);
            }
        }

        private static int _count;
        private int _skipFrame = -1;        // the frame it was made: its lead is that frame's motion

        private void Move()
        {
            if (_flight == null || _flight.Resting || Time.frameCount == _skipFrame)
            {
                return;
            }

            _flight.Advance(Time.deltaTime, World);
            Place();
            if (_flight.Touched && _landedAt < 0f)
            {
                _landedAt = Time.time;
            }

            if (_flight.Resting && SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: thrown cigarette at rest {Time.time - _landedAt:0.00} s after touching down, " +
                    $"{Time.time - _bornAt:0.00} s after the release");
            }
        }

        private void Place()
        {
            _flight.Drawn(out var centre, out var rotation);
            transform.SetPositionAndRotation(UMath.Sub(centre, rotation * new Vector3 { x = 0f, y = 0f, z = _middle }), rotation);
        }

        private static readonly WorldCast World = new WorldCast();

        private sealed class WorldCast : CigaretteFlight.ICast
        {
            public bool Line(Vector3 from, Vector3 to, out Vector3 point, out Vector3 normal)
            {
                if (Physics.Linecast(from, to, out var hit, _mask, QueryTriggerInteraction.Ignore))
                {
                    point = hit.point;
                    normal = hit.normal;
                    return true;
                }

                point = normal = UMath.Vector3Zero;
                return false;
            }
        }
    }
}
