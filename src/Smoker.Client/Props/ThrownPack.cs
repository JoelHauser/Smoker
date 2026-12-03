using System.Collections.Generic;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The crumpled empty pack thrown away after the last cigarette: a world copy made on the frame the hand lets go, exactly
    /// as it was held (place, turn, size, crush, lid, artwork), going on from the throw. PackFlight moves it (fixed steps, its own
    /// contact with terrain and high-poly collision). It has no collider, no rigidbody and no item behind it: nothing can push it
    /// and nobody can pick it up. A few at most lie about; each goes after a while.</summary>
    internal sealed class ThrownPack : MonoBehaviour
    {
        private const int MaxAlive = 3;
        private const float Gone = 90f;
        private static readonly Queue<ThrownPack> Alive = new Queue<ThrownPack>();
        private static int _mask = -1;
        private static int _count;

        private PackFlight _flight;
        private Vector3 _centre;          // the box's middle in its own frame (the copy's origin is the pack's)
        private float _bornAt, _landedAt = -1f, _startY;
        private int _skipFrame = -1;
        private readonly List<Mesh> _owned = new List<Mesh>();

        public static void Throw(PackModel pack, Vector3 velocity, Vector3 spinDegrees, float lead, Transform eye)
        {
            if (_mask == -1)
            {
                _mask = LayerMask.GetMask("Terrain", "HighPolyCollider");
            }

            var root = pack.Root;
            var go = new GameObject("SmokerEmptyPack");
            go.transform.SetPositionAndRotation(root.position, root.rotation);
            go.transform.localScale = root.lossyScale;      // (thrown from a clip event: the view's squash isn't on the hands then)
            var thrown = go.AddComponent<ThrownPack>();
            var bounds = new Bounds();
            var first = true;
            foreach (var (mesh, materials, art, local) in pack.Parts())
            {
                // its own copy of the shape as it is now: the hands' pack is bent again by the next smoke
                var copy = Instantiate(mesh);
                copy.name = "smoker_thrown_pack";
                thrown._owned.Add(copy);
                var part = new GameObject(mesh.name.Contains("lid") ? "Lid" : "Body");
                part.transform.SetParent(go.transform, false);
                part.transform.localPosition = local.GetColumn(3);
                part.transform.localRotation = local.rotation;
                part.AddComponent<MeshFilter>().sharedMesh = copy;
                var r = part.AddComponent<MeshRenderer>();
                r.sharedMaterials = materials;
                r.SetPropertyBlock(art, 0);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;     // a dropped thing casts one (in the hand it doesn't)
                CigaretteLook.InWorldLight(r);
                foreach (var c in Corners(copy.bounds))
                {
                    var p = local.MultiplyPoint3x4(c);
                    if (first)
                    {
                        bounds = new Bounds(p, Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(p);
                    }
                }
            }

            thrown._centre = bounds.center;
            var scale = go.transform.lossyScale;
            var half = Vector3.Scale(bounds.extents, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            var start = go.transform.TransformPoint(bounds.center);
            if (eye != null && World.Line(eye.position, start, out var wall, out var away) && Vector3.Dot(start - eye.position, away) < 0f)
            {
                start = wall + away * (Mathf.Min(half.x, Mathf.Min(half.y, half.z)) + 0.002f);       // a hand through a wall doesn't let go of it beyond
            }

            thrown._flight = new PackFlight(start, go.transform.rotation, half, velocity, spinDegrees);
            thrown._flight.Advance(Mathf.Clamp(lead, 0f, 0.05f), World);
            thrown.Place();
            thrown._skipFrame = Time.frameCount;
            thrown._bornAt = Time.time;
            thrown._startY = start.y;
            _count++;
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Log.LogInfo($"Smoker: empty pack thrown #{_count} at {start:F3}, {thrown._flight.Velocity.magnitude:0.00} m/s {thrown._flight.Velocity:F2}, " +
                                         $"{spinDegrees.magnitude:0} deg/s, crushed {pack.Crush:0.00}, box {half * 200f:F1} cm");
            }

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

        private static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (var i = 0; i < 8; i++)
            {
                yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            }
        }

        /// <summary>Every empty pack lying about goes (the raid is over, or the hands' owner is gone).</summary>
        public static void ClearAll()
        {
            while (Alive.Count > 0)
            {
                var old = Alive.Dequeue();
                if (old != null)
                {
                    Destroy(old.gameObject);
                }
            }
        }

        private void OnDestroy()
        {
            foreach (var m in _owned)
            {
                if (m != null)
                {
                    Destroy(m);
                }
            }
        }

        private void Update()
        {
            if (!Singleton<GameWorld>.Instantiated)
            {
                Destroy(gameObject);
                return;
            }

            if (_flight != null && !_flight.Resting && Time.frameCount != _skipFrame)
            {
                _flight.Advance(Time.deltaTime, World);
                Place();
                if (_flight.Touched && _landedAt < 0f)
                {
                    _landedAt = Time.time;
                }
            }

            var now = Time.time;
            if (_landedAt >= 0f ? now - _landedAt > Gone : now - _bornAt > 10f || transform.position.y < _startY - 50f)
            {
                Destroy(gameObject);
            }
        }

        private void Place()
        {
            _flight.Drawn(out var centre, out var rotation);
            var offset = rotation * Vector3.Scale(_centre, transform.lossyScale);
            transform.SetPositionAndRotation(centre - offset, rotation);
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

                point = normal = Vector3.zero;
                return false;
            }
        }
    }
}
