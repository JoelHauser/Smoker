using System.Collections.Generic;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace Smoker.Client
{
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
            BurnTip.Freeze(copy.transform);             // its burnt end exactly as it left the hand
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
}
