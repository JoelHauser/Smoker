using UnityEngine;

namespace Smoker.Client
{
    /// <summary>A thrown cigarette's motion: a thin rigid rod that flies, hits, bounces a little, tips over and comes to rest lying
    /// on whatever is under it. Managed math only (the world is asked through ICast), so tests can run it. Not a
    /// Rigidbody: at 1 g and 8 mm it would need its own collider (which the player and the weapon would push), and it would move on
    /// the physics clock, a frame or two away from the hand it leaves.</summary>
    internal sealed class CigaretteFlight
    {
        public interface ICast
        {
            /// <summary>The first world surface between two points.</summary>
            bool Line(Vector3 from, Vector3 to, out Vector3 point, out Vector3 normal);
        }

        public const float Radius = PropLayout.Radius;
        private readonly float _r;                         // its own (a cigar's is more)
        private const float Step = 1f / 120f;
        private const float Gravity = 9.81f;
        private const float Drag = 0.25f;                  // per metre: slowed by about 0.5 m/s each second at 1.4 m/s
        private const float SpinDrag = 1.2f;               // per second
        private const float Bounce = 0.22f, Friction = 0.55f;
        private const float GroundDrag = 7f;               // per second, the turning, while it touches something
        private const float Probe = 0.015f;                // how far off a surface the resting test starts
        private const float MostSettle = 3f;               // it lies still this long after the first touch at the latest
        private const float MostSpeed = 8f, MostSpin = 1500f;

        public Vector3 Centre, Velocity, Spin;             // the middle; m/s; rad/s (world)
        public Quaternion Rotation;                        // its axis is local +Z, the filter end at -Z
        public bool Touched { get; private set; }
        public bool Resting { get; private set; }

        private readonly float _half;                      // half its length as it left the hand
        private readonly float _perInertia;
        private Vector3 _normal = Vector3.up;
        private float _left, _since, _quiet;
        private bool _contact;

        public CigaretteFlight(Vector3 centre, Quaternion rotation, float length, Vector3 velocity, Vector3 spinDegrees, float radius = Radius)
        {
            Centre = centre;
            Rotation = rotation;
            _r = radius;
            _half = length > 0.02f ? length * 0.5f : 0.01f;
            _perInertia = 3f / (_half * _half);            // 1 / (L^2 / 12), per unit of mass
            Velocity = Limit(velocity, MostSpeed);
            Spin = Limit(spinDegrees, MostSpin) * Mathf.Deg2Rad;
        }

        private static Vector3 Limit(Vector3 v, float most)
        {
            if (float.IsNaN(v.x + v.y + v.z) || float.IsInfinity(v.x + v.y + v.z))
            {
                return Vector3.zero;
            }

            var m = v.magnitude;
            return m > most ? v * (most / m) : v;
        }

        /// <summary>Goes on by dt seconds in fixed steps, so the path is the same at any frame rate.</summary>
        public void Advance(float dt, ICast world)
        {
            _left += Mathf.Min(dt, 0.1f);
            while (_left >= Step && !Resting)
            {
                _left -= Step;
                One(Step, world);
            }
        }

        /// <summary>Where to draw it: the fixed steps plus the part of one not yet taken.</summary>
        public void Drawn(out Vector3 centre, out Quaternion rotation)
        {
            centre = Resting || _contact ? Centre : Centre + Velocity * _left;
            rotation = Resting || _contact ? Rotation : Turned(Rotation, Spin, _left);
        }

        private void One(float h, ICast world)
        {
            var speed = Velocity.magnitude;
            Velocity += Vector3.down * (Gravity * h);
            Velocity *= Mathf.Max(0f, 1f - Drag * speed * h);
            Spin *= Mathf.Max(0f, 1f - SpinDrag * h);
            var to = Centre + Velocity * h;
            _contact = false;
            // the middle never goes through anything: what comes after leans on that
            var ahead = to - Centre;
            var far = ahead.magnitude;
            if (far > 1e-6f && world.Line(Centre, to + ahead * (_r / far), out var p, out var n) && Vector3.Dot(ahead, n) < 0f)
            {
                to = p + n * _r;
                Hit(Vector3.zero, n);
            }

            Centre = to;
            Rotation = Turned(Rotation, Spin, h);
            var touching = End(1f, world);
            touching += End(-1f, world);
            touching += Under(Vector3.zero, world) ? 1 : 0;

            if (_contact)
            {
                Touched = true;
                var k = Mathf.Max(0f, 1f - GroundDrag * h);
                Spin *= k;
            }

            if (!Touched)
            {
                return;
            }

            _since += h;
            _quiet = touching >= 2 && Velocity.magnitude < 0.12f && Spin.magnitude < 1.5f ? _quiet + h : 0f;
            if (_quiet > 0.12f || _contact && _since > MostSettle)
            {
                Resting = true;
                Velocity = Spin = Vector3.zero;
            }
        }

        private Vector3 Axis => Rotation * Vector3.forward;

        private int End(float side, ICast world)
        {
            var arm = Axis * (side * _half);
            // the rod itself from its middle to this end: a wall or a corner it has swung into
            if (world.Line(Centre, Centre + arm, out var p, out var n) && Vector3.Dot(arm, n) < 0f)
            {
                var deep = Vector3.Dot(p + n * _r - (Centre + arm), n);
                if (deep > 0f)
                {
                    Centre += n * deep;
                    Hit(arm, n);
                    return 1;
                }
            }

            return Under(arm, world) ? 1 : 0;
        }

        /// <summary>A point of it nearer than its radius to the surface last touched, or to the ground.</summary>
        private bool Under(Vector3 arm, ICast world)
        {
            if (Near(arm, _normal, world))
            {
                return true;
            }

            return Vector3.Dot(_normal, Vector3.up) < 0.9f && Near(arm, Vector3.up, world);
        }

        private bool Near(Vector3 arm, Vector3 up, ICast world)
        {
            var at = Centre + arm;
            // (up from the middle's side of the surface: never from inside the wall an end has crossed)
            if (!world.Line(at + up * Probe, at - up * (_r + 0.0005f), out var p, out var n) || Vector3.Dot(n, up) < 0.3f)
            {
                return false;
            }

            var deep = Vector3.Dot(p + n * _r - at, n);
            if (deep > 0f)
            {
                Centre += n * deep;
            }

            Hit(arm, n);
            return true;
        }

        /// <summary>The surface pushes back at `arm` from the middle: a small bounce and friction.</summary>
        private void Hit(Vector3 arm, Vector3 n)
        {
            _contact = true;
            _normal = n;
            var v = Velocity + Vector3.Cross(Spin, arm);
            var into = Vector3.Dot(v, n);
            if (into >= 0f)
            {
                return;
            }

            var j = -(into < -0.35f ? 1f + Bounce : 1f) * into / Give(arm, n);      // (a slow touch doesn't bounce: it would buzz)
            Push(arm, n * j);
            v = Velocity + Vector3.Cross(Spin, arm);
            var slide = v - n * Vector3.Dot(v, n);
            var s = slide.magnitude;
            if (s > 1e-4f)
            {
                var t = slide / s;
                Push(arm, t * -Mathf.Min(s / Give(arm, t), Friction * j));
            }
        }

        private float Give(Vector3 arm, Vector3 d) => 1f + Vector3.Dot(Vector3.Cross(Vector3.Cross(arm, d) * _perInertia, arm), d);

        private void Push(Vector3 arm, Vector3 impulse)
        {
            Velocity += impulse;
            Spin += Vector3.Cross(arm, impulse) * _perInertia;
        }

        internal static Quaternion Turned(Quaternion q, Vector3 spin, float h)
        {
            var rate = spin.magnitude;
            if (rate < 1e-5f)
            {
                return q;
            }

            var half = rate * h * 0.5f;
            var s = Mathf.Sin(half) / rate;
            var r = new Quaternion(spin.x * s, spin.y * s, spin.z * s, Mathf.Cos(half)) * q;
            var m = Mathf.Sqrt(r.x * r.x + r.y * r.y + r.z * r.z + r.w * r.w);
            return new Quaternion(r.x / m, r.y / m, r.z / m, r.w / m);
        }
    }
}
