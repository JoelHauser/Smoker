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
        private Vector3 _normal = UMath.Vector3Up;
        private float _left, _since, _quiet;
        private bool _contact;

        public PackFlight(Vector3 centre, Quaternion rotation, Vector3 halfSize, Vector3 velocity, Vector3 spinDegrees)
        {
            Centre = centre;
            Rotation = rotation;
            _half = new Vector3 { x = UMath.Max(halfSize.x, 0.004f), y = UMath.Max(halfSize.y, 0.004f), z = UMath.Max(halfSize.z, 0.004f) };
            // one inertia for every axis (a box's, averaged): per unit of mass
            var a = 4f * (_half.x * _half.x + _half.y * _half.y + _half.z * _half.z) * 2f / 3f / 12f;
            _perInertia = 1f / UMath.Max(a, 1e-6f);
            Velocity = Limit(velocity, MostSpeed);
            Spin = UMath.Mul(Limit(spinDegrees, MostSpin), Mathf.Deg2Rad);
        }

        private static Vector3 Limit(Vector3 v, float most)
        {
            if (float.IsNaN(v.x + v.y + v.z) || float.IsInfinity(v.x + v.y + v.z))
            {
                return UMath.Vector3Zero;
            }

            var m = UMath.Magnitude(v);
            return m > most ? UMath.Mul(v, (most / m)) : v;
        }

        public void Advance(float dt, CigaretteFlight.ICast world)
        {
            _left += UMath.Min(dt, 0.1f);
            while (_left >= Step && !Resting)
            {
                _left -= Step;
                One(Step, world);
            }
        }

        public void Drawn(out Vector3 centre, out Quaternion rotation)
        {
            centre = Resting || _contact ? Centre : UMath.Add(Centre, UMath.Mul(Velocity, _left));
            rotation = Resting || _contact ? Rotation : CigaretteFlight.Turned(Rotation, Spin, _left);
        }

        /// <summary>Its smallest half size: how far the middle stays off what it lies on, at the least.</summary>
        private float Thin => UMath.Min(_half.x, UMath.Min(_half.y, _half.z));

        private void One(float h, CigaretteFlight.ICast world)
        {
            var speed = UMath.Magnitude(Velocity);
            Velocity = UMath.Add(Velocity, UMath.Mul(UMath.Vector3Down, (Gravity * h)));
            Velocity = UMath.Mul(Velocity, UMath.Max(0f, 1f - Drag * speed * h));
            Spin = UMath.Mul(Spin, UMath.Max(0f, 1f - SpinDrag * h));
            var to = UMath.Add(Centre, UMath.Mul(Velocity, h));
            _contact = false;
            var ahead = UMath.Sub(to, Centre);
            var far = UMath.Magnitude(ahead);
            if (far > 1e-6f && world.Line(Centre, UMath.Add(to, UMath.Mul(ahead, (Thin / far))), out var p, out var n) && UMath.Dot(ahead, n) < 0f)
            {
                to = UMath.Add(p, UMath.Mul(n, Thin));
                Hit(UMath.Vector3Zero, n);
            }

            Centre = to;
            Rotation = CigaretteFlight.Turned(Rotation, Spin, h);

            // the four corners lowest toward what it last touched (or the ground)
            var touching = 0;
            var down = UMath.Neg(_normal);
            for (var i = 0; i < 8; i++)
            {
                var arm = Rotation * new Vector3 { x = (i & 1) == 0 ? -_half.x : _half.x, y = (i & 2) == 0 ? -_half.y : _half.y, z = (i & 4) == 0 ? -_half.z : _half.z };
                if (UMath.Dot(arm, down) < 0f)
                {
                    continue;
                }

                touching += Corner(arm, world) ? 1 : 0;
            }

            if (_contact)
            {
                Touched = true;
                Spin = UMath.Mul(Spin, UMath.Max(0f, 1f - GroundDrag * h));
            }

            if (!Touched)
            {
                return;
            }

            _since += h;
            _quiet = touching >= 3 && UMath.Magnitude(Velocity) < 0.08f && UMath.Magnitude(Spin) < 1.2f ? _quiet + h : 0f;
            if (_quiet > 0.15f || _contact && _since > MostSettle)
            {
                Resting = true;
                Velocity = Spin = UMath.Vector3Zero;
            }
        }

        private bool Corner(Vector3 arm, CigaretteFlight.ICast world)
        {
            if (world.Line(Centre, UMath.Add(Centre, arm), out var p, out var n) && UMath.Dot(arm, n) < 0f)
            {
                var deep = UMath.Dot(UMath.Sub(p, (UMath.Add(Centre, arm))), n);
                if (deep > 0f)
                {
                    Centre = UMath.Add(Centre, UMath.Mul(n, deep));
                    Hit(arm, n);
                    return true;
                }
            }

            var at = UMath.Add(Centre, arm);
            if (!world.Line(UMath.Add(at, UMath.Mul(_normal, Probe)), UMath.Sub(at, UMath.Mul(_normal, 0.0008f)), out var q, out var m) || UMath.Dot(m, _normal) < 0.3f)
            {
                if (UMath.Dot(_normal, UMath.Vector3Up) >= 0.9f ||
                    !world.Line(UMath.Add(at, UMath.Mul(UMath.Vector3Up, Probe)), UMath.Sub(at, UMath.Mul(UMath.Vector3Up, 0.0008f)), out q, out m) || m.y < 0.3f)
                {
                    return false;
                }
            }

            var into = UMath.Dot(UMath.Sub(q, at), m);
            if (into > 0f)
            {
                Centre = UMath.Add(Centre, UMath.Mul(m, into));
            }

            Hit(arm, m);
            return true;
        }

        private void Hit(Vector3 arm, Vector3 n)
        {
            _contact = true;
            _normal = n;
            var v = UMath.Add(Velocity, UMath.Cross(Spin, arm));
            var into = UMath.Dot(v, n);
            if (into >= 0f)
            {
                return;
            }

            var j = -(into < -0.4f ? 1f + Bounce : 1f) * into / Give(arm, n);
            Push(arm, UMath.Mul(n, j));
            v = UMath.Add(Velocity, UMath.Cross(Spin, arm));
            var slide = UMath.Sub(v, UMath.Mul(n, UMath.Dot(v, n)));
            var s = UMath.Magnitude(slide);
            if (s > 1e-4f)
            {
                var t = UMath.Div(slide, s);
                Push(arm, UMath.Mul(t, -UMath.Min(s / Give(arm, t), Friction * j)));
            }
        }

        private float Give(Vector3 arm, Vector3 d) => 1f + UMath.Dot(UMath.Cross(UMath.Mul(UMath.Cross(arm, d), _perInertia), arm), d);

        private void Push(Vector3 arm, Vector3 impulse)
        {
            Velocity = UMath.Add(Velocity, impulse);
            Spin = UMath.Add(Spin, UMath.Mul(UMath.Cross(arm, impulse), _perInertia));
        }
    }
}
