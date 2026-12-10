using System.Collections.Generic;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>A dropped match: falls with the hand's motion, tumbles, lands and lies there. A storm match (or a match
    /// dropped mid-light) keeps burning a few seconds, its flame upright and alive (its own FlameFx: the copy used to
    /// carry a frozen snapshot of the held flame's ribbon), then dies down; gone after 20 s. Copies of the held match,
    /// so it looks exactly as it did in the fingers (char included).</summary>
    internal sealed class FallingMatch : MonoBehaviour
    {
        public FallingMatch(System.IntPtr pointer) : base(pointer) { }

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
                for (var i = 0; i < UMath.Min(src.sharedMaterials.Length, dst.sharedMaterials.Length); i++)
                {
                    EngineSafe.Set("Renderer.GetPropertyBlock(material)", () => src.GetPropertyBlock(block, i));
                    dst.SetPropertyBlock(block, i);
                }
            }

            copy.SetActive(true);
            var m = copy.AddComponent<FallingMatch>();
            m._velocity = UMath.Add(UMath.Mul(UMath.ClampMagnitude(velocity, 3f), 0.6f), UMath.Mul(Random.insideUnitSphere, 0.1f));
            m._spin = UMath.Mul(Random.insideUnitSphere, 400f);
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
                        SmokerPlugin.Logger.LogWarning($"Smoker: the dropped match's flame stays plain: {ex.Message}");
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

            var dt = UMath.Min(Time.deltaTime, 0.05f);
            if (_flame != null && _flame.gameObject.activeSelf)
            {
                if (Time.time >= _burnUntil)
                {
                    _flame.gameObject.SetActive(false);       // FlameFx dies it down from here
                }
                else
                {
                    _flame.rotation = Quaternion.LookRotation(UMath.Vector3Up, UMath.Abs(transform.forward.y) < 0.95f ? transform.forward : transform.up);
                    if (_fx != null)
                    {
                        // the last second and a half it burns lower as the stick runs out
                        _fx.HeightScale = UMath.Lerp(0.55f, 1f, UMath.Clamp01((_burnUntil - Time.time) / 1.5f));
                    }
                }
            }

            _fx?.Tick(UMath.Vector3Up);

            if (_landedAt >= 0f)
            {
                return;
            }

            _velocity = UMath.Add(
            _velocity, UMath.Mul(Physics.gravity, dt));
            _velocity = UMath.Mul(_velocity, 1f - 0.4f * dt);
            var step = UMath.Mul(_velocity, dt);
            if (Physics.Raycast(transform.position, UMath.Normalized(step), out var hit, UMath.Magnitude(step) + 0.01f, _mask, QueryTriggerInteraction.Ignore))
            {
                _landedAt = Time.time;
                var along = Vector3.ProjectOnPlane(transform.forward, hit.normal);
                if (UMath.SqrMagnitude(along) < 1e-4f)
                {
                    along = Vector3.ProjectOnPlane(Random.onUnitSphere, hit.normal);
                }

                transform.SetPositionAndRotation(UMath.Add(hit.point, UMath.Mul(hit.normal, 0.0015f)), Quaternion.LookRotation(UMath.Normalized(along), hit.normal));
                return;
            }

            transform.position = UMath.Add(
            transform.position, step);
            transform.rotation = Quaternion.AngleAxis(UMath.Magnitude(_spin) * dt, UMath.Normalized(_spin)) * transform.rotation;
        }
    }
}
