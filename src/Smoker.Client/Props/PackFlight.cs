using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The crumpled empty pack's motion once thrown: a light box of card (its crushed size) that flies with a lot of air
    /// drag for its weight, lands with little bounce, drags and tips onto its flattest side and lies still. Managed math only
    /// (the world is asked through CigaretteFlight.ICast), so tests run it. Like the thrown cigarette, no Rigidbody and no collider:
    /// the player can't kick it about or be pushed by it, and it moves on the frame clock from the hand that let it go.</summary>
    internal sealed class PackFlight
    {
        private const float Step = 1f / 120f;
        private const float Gravity = 9.81f;
        private const float Drag = 0.9f;                   // per metre: card is light for its size (about 2 m/s lost each second at 2.5 m/s)
        private const float SpinDrag = 2.5f;               // per second, in the air
        private const float Bounce = 0.12f, Friction = 0.7f;
        private const float GroundDrag = 10f;              // per second, the turning, while it touches something
        private const float Probe = 0.02f;
        private const float MostSettle = 2.5f;             // it lies still this long after the first touch at the latest
        private const float MostSpeed = 7f, MostSpin = 900f;

        public Vector3 Centre, Velocity, Spin;             // m/s; rad/s (world)
        public Quaternion Rotation;
        public bool Touched { get; private set; }
        public bool Resting { get; private set; }

        private readonly Vector3 _half;                    // the box's half sizes (its own axes)
        private readonly float _perInertia;
        private Vector3 _normal = Vector3.up;
        private float _left, _since, _quiet;
        private bool _contact;

        public PackFlight(Vector3 centre, Quaternion rotation, Vector3 halfSize, Vector3 velocity, Vector3 spinDegrees)
        {
            Centre = centre;
            Rotation = rotation;
            _half = new Vector3(Mathf.Max(halfSize.x, 0.004f), Mathf.Max(halfSize.y, 0.004f), Mathf.Max(halfSize.z, 0.004f));
            // one inertia for every axis (a box's, averaged): per unit of mass
            var a = 4f * (_half.x * _half.x + _half.y * _half.y + _half.z * _half.z) * 2f / 3f / 12f;
            _perInertia = 1f / Mathf.Max(a, 1e-6f);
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

        public void Advance(float dt, CigaretteFlight.ICast world)
        {
            _left += Mathf.Min(dt, 0.1f);
            while (_left >= Step && !Resting)
            {
                _left -= Step;
                One(Step, world);
            }
        }

        public void Drawn(out Vector3 centre, out Quaternion rotation)
        {
            centre = Resting || _contact ? Centre : Centre + Velocity * _left;
            rotation = Resting || _contact ? Rotation : CigaretteFlight.Turned(Rotation, Spin, _left);
        }

        /// <summary>Its smallest half size: how far the middle stays off what it lies on, at the least.</summary>
        private float Thin => Mathf.Min(_half.x, Mathf.Min(_half.y, _half.z));

        private void One(float h, CigaretteFlight.ICast world)
        {
            var speed = Velocity.magnitude;
            Velocity += Vector3.down * (Gravity * h);
            Velocity *= Mathf.Max(0f, 1f - Drag * speed * h);
            Spin *= Mathf.Max(0f, 1f - SpinDrag * h);
            var to = Centre + Velocity * h;
            _contact = false;
            var ahead = to - Centre;
            var far = ahead.magnitude;
            if (far > 1e-6f && world.Line(Centre, to + ahead * (Thin / far), out var p, out var n) && Vector3.Dot(ahead, n) < 0f)
            {
                to = p + n * Thin;
                Hit(Vector3.zero, n);
            }

            Centre = to;
            Rotation = CigaretteFlight.Turned(Rotation, Spin, h);

            // the four corners lowest toward what it last touched (or the ground)
            var touching = 0;
            var down = -_normal;
            for (var i = 0; i < 8; i++)
            {
                var arm = Rotation * new Vector3((i & 1) == 0 ? -_half.x : _half.x, (i & 2) == 0 ? -_half.y : _half.y, (i & 4) == 0 ? -_half.z : _half.z);
                if (Vector3.Dot(arm, down) < 0f)
                {
                    continue;
                }

                touching += Corner(arm, world) ? 1 : 0;
            }

            if (_contact)
            {
                Touched = true;
                Spin *= Mathf.Max(0f, 1f - GroundDrag * h);
            }

            if (!Touched)
            {
                return;
            }

            _since += h;
            _quiet = touching >= 3 && Velocity.magnitude < 0.08f && Spin.magnitude < 1.2f ? _quiet + h : 0f;
            if (_quiet > 0.15f || _contact && _since > MostSettle)
            {
                Resting = true;
                Velocity = Spin = Vector3.zero;
            }
        }

        private bool Corner(Vector3 arm, CigaretteFlight.ICast world)
        {
            if (world.Line(Centre, Centre + arm, out var p, out var n) && Vector3.Dot(arm, n) < 0f)
            {
                var deep = Vector3.Dot(p - (Centre + arm), n);
                if (deep > 0f)
                {
                    Centre += n * deep;
                    Hit(arm, n);
                    return true;
                }
            }

            var at = Centre + arm;
            if (!world.Line(at + _normal * Probe, at - _normal * 0.0008f, out var q, out var m) || Vector3.Dot(m, _normal) < 0.3f)
            {
                if (Vector3.Dot(_normal, Vector3.up) >= 0.9f ||
                    !world.Line(at + Vector3.up * Probe, at - Vector3.up * 0.0008f, out q, out m) || m.y < 0.3f)
                {
                    return false;
                }
            }

            var into = Vector3.Dot(q - at, m);
            if (into > 0f)
            {
                Centre += m * into;
            }

            Hit(arm, m);
            return true;
        }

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

            var j = -(into < -0.4f ? 1f + Bounce : 1f) * into / Give(arm, n);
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
    }
}
