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
        public ThrownPack(System.IntPtr pointer) : base(pointer) { }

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
                part.transform.localPosition = UMath.ToVector3(local.GetColumn(3));
                part.transform.localRotation = local.rotation;
                part.AddComponent<MeshFilter>().sharedMesh = copy;
                var r = part.AddComponent<MeshRenderer>();
                r.sharedMaterials = materials;
                r.SetPropertyBlock(art, 0);
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;     // a dropped thing casts one (in the hand it doesn't)
                CigaretteLook.InWorldLight(r);
                foreach (var c in Corners(copy.bounds))
                {
                    var p = UMath.MultiplyPoint3x4(local, c);
                    if (first)
                    {
                        bounds = new Bounds(p, UMath.Vector3Zero);
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(p);
                    }
                }
            }

            thrown._centre = UMath.Center(bounds);
            var scale = go.transform.lossyScale;
            var half = UMath.Scale(UMath.Extents(bounds), new Vector3 { x = UMath.Abs(scale.x), y = UMath.Abs(scale.y), z = UMath.Abs(scale.z) });
            var start = go.transform.TransformPoint(UMath.Center(bounds));
            if (eye != null && World.Line(eye.position, start, out var wall, out var away) && UMath.Dot(UMath.Sub(start, eye.position), away) < 0f)
            {
                start = UMath.Add(wall, UMath.Mul(away, (UMath.Min(half.x, UMath.Min(half.y, half.z)) + 0.002f)));       // a hand through a wall doesn't let go of it beyond
            }

            thrown._flight = new PackFlight(start, go.transform.rotation, half, velocity, spinDegrees);
            thrown._flight.Advance(UMath.Clamp(lead, 0f, 0.05f), World);
            thrown.Place();
            thrown._skipFrame = Time.frameCount;
            thrown._bornAt = Time.time;
            thrown._startY = start.y;
            _count++;
            if (SmokerPlugin.DebugLog.Value)
            {
                SmokerPlugin.Logger.LogInfo($"Smoker: empty pack thrown #{_count} at {start.ToString("F3")}, {UMath.Magnitude(thrown._flight.Velocity):0.00} m/s {thrown._flight.Velocity.ToString("F2")}, " +
                                         $"{UMath.Magnitude(spinDegrees):0} deg/s, crushed {pack.Crush:0.00}, box {(UMath.Mul(half, 200f)).ToString("F1")} cm");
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
                yield return UMath.Add(UMath.Center(b), UMath.Scale(UMath.Extents(b), new Vector3 { x = (i & 1) == 0 ? -1 : 1, y = (i & 2) == 0 ? -1 : 1, z = (i & 4) == 0 ? -1 : 1 }));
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
            var offset = rotation * UMath.Scale(_centre, transform.lossyScale);
            transform.SetPositionAndRotation(UMath.Sub(centre, offset), rotation);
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
