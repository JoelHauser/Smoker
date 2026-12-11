using System;

namespace Smoker.Client
{
    /// <summary>The smoke's motion, in plain C# (no UnityEngine), so the offline renderer (tools/art `smoke` mode) runs
    /// the very code the game runs. CigaretteSmoke and ExhaleFx own one each and only copy its particles into a
    /// ParticleSystem for drawing; every Unity particle module is off.
    ///
    /// The model (2026-11-26 rework, Joel's brief point 4), from how real smoke moves:
    /// - Smoke is a tracer in the air: each particle moves with the local air velocity, which is a sum of
    ///   (a) what the source gave it (the breath's jet, the hand's motion), decaying fast (a jet's centre-line
    ///       speed falls roughly as 1/distance: here (1 + t/tau)^-1.5, so ~1.5 m/s at the lips, ~0.3 m/s after 0.15 s,
    ///       a few cm/s after a second);
    ///   (b) buoyancy: warm smoke rises, a few cm/s for a breath, 10-15 cm/s in a cigarette's own thin plume;
    ///   (c) turbulence: a divergence-free random field (a sum of transverse plane waves with a Kolmogorov-like
    ///       spectrum, each drifting in time), so neighbouring particles stay together and get stretched into curling
    ///       filaments instead of clumping into blobs (Unity's noise module is not divergence-free: it bunches particles);
    ///   (d) a very slow, large draught that leans the whole column.
    /// - Turbulence comes in with age: the tip's plume rises laminar (a straight thin ribbon) for its first ~10 cm and
    ///   then breaks into curls; the breath leaves the mouth as one coherent jet and breaks up as it slows.
    /// - Particles grow by diffusion (and the jet's spread) and their opacity follows from conserving the smoke: optical
    ///   depth falls with the area it is spread over, so dissipation is spreading, not a fade curve.
    /// - Nothing is ever parented: what is out moves only with the air; a moving hand leaves a trail behind.</summary>
    internal struct V3
    {
        public float X, Y, Z;

        public V3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static readonly V3 Zero = new V3(0f, 0f, 0f);
        public static readonly V3 Up = new V3(0f, 1f, 0f);

        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static V3 operator -(V3 a) => new V3(-a.X, -a.Y, -a.Z);
        public static V3 operator *(V3 a, float s) => new V3(a.X * s, a.Y * s, a.Z * s);
        public static V3 operator *(float s, V3 a) => new V3(a.X * s, a.Y * s, a.Z * s);

        public static float Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        public float Length => (float)Math.Sqrt(X * X + Y * Y + Z * Z);

        public V3 Normalized
        {
            get
            {
                var l = Length;
                return l > 1e-8f ? this * (1f / l) : Zero;
            }
        }

        public static V3 Lerp(V3 a, V3 b, float t) => a + (b - a) * t;

        public static V3 ClampLength(V3 a, float max)
        {
            var l = a.Length;
            return l > max && l > 0f ? a * (max / l) : a;
        }

        public bool Finite => !(float.IsNaN(X) || float.IsNaN(Y) || float.IsNaN(Z) || float.IsInfinity(X) || float.IsInfinity(Y) || float.IsInfinity(Z));
    }

    /// <summary>Small deterministic random source (xorshift), so a seed reproduces a smoke offline.</summary>
    internal sealed class SmokeRng
    {
        private uint _s;

        public SmokeRng(uint seed) => _s = seed == 0 ? 0x9E3779B9u : seed;

        public uint NextUInt()
        {
            _s ^= _s << 13;
            _s ^= _s >> 17;
            _s ^= _s << 5;
            return _s;
        }

        public float Value => (NextUInt() >> 8) * (1f / 16777216f);

        public float Range(float a, float b) => a + (b - a) * Value;

        public V3 OnSphere()
        {
            var z = Range(-1f, 1f);
            var a = Range(0f, 6.2831853f);
            var r = (float)Math.Sqrt(Math.Max(0f, 1f - z * z));
            return new V3(r * (float)Math.Cos(a), r * (float)Math.Sin(a), z);
        }

        public V3 InSphere() => OnSphere() * (float)Math.Pow(Value, 1.0 / 3.0);
    }

    /// <summary>A divergence-free random velocity field: transverse plane waves u = sum a_m cos(k_m.x - w_m t + phi_m),
    /// a_m perpendicular to k_m (so div u = 0 exactly), wavelengths log-spaced between min and max, amplitudes on a
    /// Kolmogorov-like spectrum (|a| ~ wavelength^(1/3)), each mode drifting at its eddy turnover rate. rms is the field's
    /// root-mean-square speed.</summary>
    internal sealed class Turbulence
    {
        private readonly V3[] _k, _a;
        private readonly float[] _phase, _omega;

        public Turbulence(SmokeRng rng, int modes, float minWave, float maxWave, float rms, float turnover = 0.6f)
        {
            _k = new V3[modes];
            _a = new V3[modes];
            _phase = new float[modes];
            _omega = new float[modes];
            var sum = 0f;
            for (var m = 0; m < modes; m++)
            {
                var f = modes > 1 ? (m + rng.Range(-0.35f, 0.35f)) / (modes - 1) : 0.5f;
                var wave = minWave * (float)Math.Pow(maxWave / minWave, Math.Max(0f, Math.Min(1f, f)));
                var dir = rng.OnSphere();
                _k[m] = dir * (6.2831853f / wave);
                var side = V3.Cross(dir, rng.OnSphere()).Normalized;
                if (side.Length < 0.5f)
                {
                    side = V3.Cross(dir, new V3(0.3f, 0.9f, 0.1f)).Normalized;
                }

                var amp = (float)Math.Pow(wave, 1.0 / 3.0);
                _a[m] = side * amp;
                sum += amp * amp * 0.5f;
                _phase[m] = rng.Range(0f, 6.2831853f);
                // an eddy of size L turns over in ~L/u: the small ones change fastest
                _omega[m] = turnover * 6.2831853f * rms / wave * rng.Range(0.7f, 1.3f);
            }

            var norm = sum > 0f ? rms / (float)Math.Sqrt(sum) : 0f;
            for (var m = 0; m < modes; m++)
            {
                _a[m] = _a[m] * norm;
            }
        }

        public V3 At(V3 p, float t)
        {
            // (the hottest loop of the mod: every particle, every mode, every frame; plain locals)
            float x = p.X, y = p.Y, z = p.Z, ux = 0f, uy = 0f, uz = 0f;
            for (var m = 0; m < _k.Length; m++)
            {
                ref var k = ref _k[m];
                ref var a = ref _a[m];
                var c = MathF.Cos(k.X * x + k.Y * y + k.Z * z - _omega[m] * t + _phase[m]);
                ux += a.X * c;
                uy += a.Y * c;
                uz += a.Z * c;
            }

            return new V3(ux, uy, uz);
        }
    }

    internal static class SmokeMath
    {
        public static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

        /// <summary>GLSL smoothstep: 0 below e0, 1 above e1 (not Mathf.SmoothStep).</summary>
        public static float Edge(float e0, float e1, float x)
        {
            var t = Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        public static float Opacity(float tau) => 1f - (float)Math.Exp(-Math.Max(0f, tau));
    }

    /// <summary>The particles one smoke draws, as the renderer wants them (the Unity side copies these).</summary>
    internal abstract class SmokeParticles
    {
        public readonly int Max;
        public readonly V3[] Pos, Vel, Draw;          // Draw: the velocity a stretched particle is drawn along
        public readonly float[] Age, Life, Size, Alpha, Shade, Rot;
        public readonly uint[] Seed;
        public readonly bool[] Fresh;                  // emitted since the last Step (not moved yet)
        public int Count;

        protected SmokeParticles(int max)
        {
            Max = max;
            Pos = new V3[max];
            Vel = new V3[max];
            Draw = new V3[max];
            Age = new float[max];
            Life = new float[max];
            Size = new float[max];
            Alpha = new float[max];
            Shade = new float[max];
            Rot = new float[max];
            Seed = new uint[max];
            Fresh = new bool[max];
        }

        protected abstract void Move(int from, int to);

        /// <summary>Drop particles that are done, keeping order (oldest first).</summary>
        protected void Compact()
        {
            var w = 0;
            for (var i = 0; i < Count; i++)
            {
                if (Age[i] < Life[i] && Pos[i].Finite)
                {
                    if (w != i)
                    {
                        Pos[w] = Pos[i];
                        Vel[w] = Vel[i];
                        Draw[w] = Draw[i];
                        Age[w] = Age[i];
                        Life[w] = Life[i];
                        Size[w] = Size[i];
                        Alpha[w] = Alpha[i];
                        Shade[w] = Shade[i];
                        Rot[w] = Rot[i];
                        Seed[w] = Seed[i];
                        Fresh[w] = Fresh[i];
                        Move(i, w);
                    }

                    w++;
                }
            }

            Count = w;
        }

        /// <summary>Make room for one more: the oldest goes when full.</summary>
        protected int Slot()
        {
            if (Count >= Max)
            {
                Age[0] = Life[0];
                Compact();
            }

            return Count++;
        }

        /// <summary>Fade what sits right at the eye (walking into the smoke, a breath still at the lips): a big quad at
        /// the eye reads as a flat sheet.</summary>
        public void FadeNear(V3 eye)
        {
            for (var i = 0; i < Count; i++)
            {
                var d = (Pos[i] - eye).Length;
                var near = SmokeMath.Edge(0.07f, 0.24f, d);
                var bulk = SmokeMath.Clamp01(1.7f - Size[i] / Math.Max(d, 0.01f));
                Alpha[i] *= near * bulk;
            }
        }
    }

    /// <summary>The cigarette's own smoke: a thin plume from the burning tip, a smooth rising ribbon for its first
    /// ~10 cm that wavers, then curls and breaks into widening, fading filaments (laminar to turbulent). Drawn as
    /// small soft particles stretched along their motion, emitted close enough together (~1-2 mm apart) that they
    /// overlap into one continuous strand.</summary>
    internal sealed class TipPlume : SmokeParticles
    {
        public const int Capacity = 300;
        public const float EmitRate = 70f;           // particles a second: spacing, not density (opacity carries that)
        private readonly SmokeRng _rng;
        private readonly Turbulence _eddies, _draught;
        private readonly float[] _size0, _tau0, _spin;
        private readonly V3[] _push;
        private float _time, _carry;
        private V3 _last;
        private bool _hasLast;

        public TipPlume(uint seed) : base(Capacity)
        {
            _rng = new SmokeRng(seed);
            _size0 = new float[Capacity];
            _tau0 = new float[Capacity];
            _spin = new float[Capacity];
            _push = new V3[Capacity];
            // curls of 1.5-9 cm (the size a cigarette's plume breaks into), ~5 cm/s once fully broken up
            _eddies = new Turbulence(_rng, 14, 0.015f, 0.09f, 0.055f, 0.9f);
            // a room's draught: half a metre to two metres across, a centimetre or two a second, slow
            _draught = new Turbulence(_rng, 5, 0.5f, 2.2f, 0.018f, 0.25f);
        }

        protected override void Move(int from, int to)
        {
            _size0[to] = _size0[from];
            _tau0[to] = _tau0[from];
            _spin[to] = _spin[from];
            _push[to] = _push[from];
        }

        /// <summary>Smoke production this frame at `tip` (world, as rendered). strength 1 = a cigarette at rest; the
        /// particle count is fixed by EmitRate (continuity), strength only sets how dense they are. tipVelocity: the
        /// tip's own velocity; the smoke keeps a little of it, briefly (it is made in still air).</summary>
        public void Emit(V3 tip, V3 tipVelocity, float dt, float strength)
        {
            if (dt <= 0f || strength <= 0f)
            {
                Break();
                return;
            }

            _carry += dt * EmitRate;
            var n = (int)_carry;
            _carry -= n;
            var from = _hasLast && (tip - _last).Length < 0.2f ? _last : tip;
            var push = V3.ClampLength(tipVelocity * 0.15f, 0.12f);
            // a slow breathing in how much smoke comes off (the coal flares and dims)
            var pulse = 0.8f + 0.2f * (float)Math.Sin(_time * 2.1f) * (float)Math.Sin(_time * 0.77f + 1f);
            for (var k = 0; k < n; k++)
            {
                var i = Slot();
                // spread along this frame's path: a moving hand leaves a continuous trail, not a dotted one
                Pos[i] = V3.Lerp(from, tip, (k + 1f) / n) + _rng.InSphere() * 0.0008f;
                Age[i] = 0f;
                Life[i] = _rng.Range(3.0f, 3.6f);
                _size0[i] = _rng.Range(0.0022f, 0.003f);
                _tau0[i] = 0.32f * strength * pulse * _rng.Range(0.85f, 1.15f);
                _spin[i] = _rng.Range(-40f, 40f);
                _push[i] = push;
                Rot[i] = _rng.Range(0f, 360f);
                Seed[i] = _rng.NextUInt();
                Size[i] = _size0[i];
                Alpha[i] = 0f;
                Shade[i] = 1f;
                Vel[i] = V3.Up * 0.04f + push;
                Draw[i] = Vel[i];
                Fresh[i] = true;
            }

            _last = tip;
            _hasLast = true;
        }

        /// <summary>A pause in the stream (drawing on it, hidden): the next smoke doesn't join on to the old.</summary>
        public void Break() => _hasLast = false;

        public void Step(float dt)
        {
            if (dt <= 0f)
            {
                return;
            }

            dt = Math.Min(dt, 0.05f);
            _time += dt;
            var draught = V3.Zero;
            var any = false;
            for (var i = 0; i < Count; i++)
            {
                if (!Fresh[i])
                {
                    Age[i] += dt;
                }

                var a = Age[i];
                // the plume's own rise: accelerates off the coal, then slows as it mixes with the room's air
                var rise = 0.15f * (1f - (float)Math.Exp(-a / 0.18f)) / (1f + 0.45f * a) + 0.012f;
                // laminar first (a faint waver only), breaking up from ~0.4 s (~6 cm up), fully turbulent by ~1.5 s
                var turb = 0.12f + 0.88f * SmokeMath.Edge(0.35f, 1.5f, a);
                if (!any)
                {
                    draught = _draught.At(Pos[i], _time);
                    any = true;
                }

                var v = V3.Up * rise + _push[i] * (float)Math.Exp(-a / 0.08f) + _eddies.At(Pos[i], _time) * turb + draught;
                if (!Fresh[i])
                {
                    Pos[i] = Pos[i] + v * dt;
                }

                Vel[i] = v;
                Fresh[i] = false;
                // a few mm at the tip, diffusing to ~4 cm wide by the time it is gone
                var s = _size0[i] + 0.0045f * a + 0.0032f * a * a;
                Size[i] = s;
                var tau = _tau0[i] * (float)Math.Pow(_size0[i] / s, 1.25);
                var fadeIn = SmokeMath.Edge(0f, 0.05f, a);
                var fadeOut = 1f - SmokeMath.Edge(Life[i] * 0.55f, Life[i], a);
                Alpha[i] = SmokeMath.Opacity(tau) * fadeIn * fadeOut;
                Rot[i] += _spin[i] * dt * (float)Math.Exp(-a);
                // drawn along its motion, capped so a fast trail doesn't streak
                Draw[i] = V3.ClampLength(v, 0.25f);
                Shade[i] = 1f;
            }

            Compact();
        }
    }

    /// <summary>One or more breaths out: each a jet from the lips that starts as a coherent dense column, slows fast,
    /// rises a little (warm, humid), spreads and breaks into soft irregular wisps, and thins away over ~3 s. Two kinds
    /// of particle ride the same air: soft billows (the body) and small stretched wisps (filaments along the flow, at the
    /// edges and in the wake).</summary>
    internal sealed class BreathCloud : SmokeParticles
    {
        public const int Capacity = 160;
        private readonly SmokeRng _rng;
        private readonly Turbulence _eddies, _draught;
        private readonly float[] _size0, _tau0, _spin, _v0, _jetTau, _turbGain, _growth;
        private readonly bool[] _wisp;
        private readonly V3[] _dir, _inherit;
        private float _time;

        // the breath in progress
        private float _breathAt = -100f, _length, _strength, _bodyCarry, _wispCarry, _aimSeed;

        public BreathCloud(uint seed) : base(Capacity)
        {
            _rng = new SmokeRng(seed);
            _size0 = new float[Capacity];
            _tau0 = new float[Capacity];
            _spin = new float[Capacity];
            _v0 = new float[Capacity];
            _jetTau = new float[Capacity];
            _turbGain = new float[Capacity];
            _growth = new float[Capacity];
            _wisp = new bool[Capacity];
            _dir = new V3[Capacity];
            _inherit = new V3[Capacity];
            // eddies 3-25 cm across, ~4.5 cm/s
            _eddies = new Turbulence(_rng, 16, 0.03f, 0.25f, 0.045f, 0.8f);
            _draught = new Turbulence(_rng, 5, 0.6f, 2.5f, 0.015f, 0.25f);
        }

        public bool IsWisp(int i) => _wisp[i];

        protected override void Move(int from, int to)
        {
            _size0[to] = _size0[from];
            _tau0[to] = _tau0[from];
            _spin[to] = _spin[from];
            _v0[to] = _v0[from];
            _jetTau[to] = _jetTau[from];
            _turbGain[to] = _turbGain[from];
            _growth[to] = _growth[from];
            _wisp[to] = _wisp[from];
            _dir[to] = _dir[from];
            _inherit[to] = _inherit[from];
        }

        public bool Breathing => _time - _breathAt < _length;

        /// <summary>Cold air (ExhaleFx sets it from the season): 1 mild; above 1 the breath's vapour condenses into a bigger,
        /// wider, longer-lived cloud.</summary>
        public float Cold { get; set; } = 1f;

        /// <summary>End the breath in progress (what is out carries on).</summary>
        public void Hush() => _length = 0f;

        /// <summary>Start a breath out. strength 1: a full exhale (~1.1 s); below 1 a small mouth puff, shorter, weaker,
        /// thinner.</summary>
        public void Breathe(float strength)
        {
            _strength = Math.Max(0.1f, Math.Min(1f, strength));
            _breathAt = _time;
            _length = _rng.Range(0.95f, 1.3f) * (0.4f + 0.6f * _strength) * (1f + 0.25f * (Cold - 1f));
            _bodyCarry = 0f;
            _wispCarry = 0f;
            _aimSeed = _rng.Range(0f, 100f);
        }

        /// <summary>One frame: emit from the lips while a breath lasts (mouth: where the breath leaves, world; forward:
        /// its direction; right: the head's right; headVelocity: carried by the air leaving the moving mouth), then move
        /// everything on.</summary>
        public void Update(float dt, V3 mouth, V3 forward, V3 right, V3 headVelocity)
        {
            if (dt <= 0f)
            {
                return;
            }

            dt = Math.Min(dt, 0.05f);
            _time += dt;
            var u = (_time - _breathAt) / Math.Max(_length, 0.01f);
            if (u >= 0f && u <= 1f)
            {
                EmitBreath(u, dt, mouth, forward, right, headVelocity);
            }

            Step(dt);
        }

        private void EmitBreath(float u, float dt, V3 mouth, V3 forward, V3 right, V3 headVelocity)
        {
            // flow through the lips: up in a tenth of the breath, then tailing off
            var flow = u < 0.12f ? u / 0.12f : (float)Math.Exp(-(u - 0.12f) * 2.4f);
            _bodyCarry += dt * 46f * (0.45f + 0.55f * _strength) * flow;
            _wispCarry += dt * 40f * (0.45f + 0.55f * _strength) * flow;
            var bodies = (int)_bodyCarry;
            var wisps = (int)_wispCarry;
            _bodyCarry -= bodies;
            _wispCarry -= wisps;
            var up = V3.Cross(forward, right).Normalized;
            if (V3.Dot(up, V3.Up) < 0f)
            {
                up = -up;
            }

            // the breath's aim wanders a few degrees over its length (lips and head are never still)
            var t = _time - _breathAt;
            var aim = (forward + right * (0.06f * (float)Math.Sin(t * 3.1f + _aimSeed)) + up * (0.05f * (float)Math.Sin(t * 2.3f + _aimSeed * 1.7f))).Normalized;
            // pressure falls over the breath: what leaves late is slower and lags behind as the column's tail
            var speed = 1.6f * (1f - 0.55f * u) * (0.5f + 0.5f * _strength);
            for (var k = 0; k < bodies + wisps; k++)
            {
                var wisp = k >= bodies;
                var i = Slot();
                var cone = wisp ? 0.16f : 0.1f;      // radians off the aim: a jet spreads at ~12 degrees
                var off = _rng.OnSphere();
                off = off - aim * V3.Dot(off, aim);
                var dir = (aim + off * (cone * _rng.Range(0f, 1f))).Normalized;
                _dir[i] = dir;
                _v0[i] = speed * _rng.Range(0.8f, 1.15f) * (wisp ? 1.1f : 1f);
                _jetTau[i] = _rng.Range(0.07f, 0.1f);
                _inherit[i] = V3.ClampLength(headVelocity, 3f);
                _wisp[i] = wisp;
                _turbGain[i] = wisp ? _rng.Range(1.3f, 1.8f) : _rng.Range(0.8f, 1.1f);
                _size0[i] = (wisp ? _rng.Range(0.006f, 0.01f) : _rng.Range(0.016f, 0.024f)) * (0.75f + 0.25f * _strength) * Cold;
                _growth[i] = (wisp ? 0.55f : 1f) * Cold;
                _tau0[i] = (wisp ? 0.45f : 0.6f) * (0.6f + 0.4f * _strength) * _rng.Range(0.75f, 1.2f) * (0.55f + 0.45f * flow);
                _spin[i] = _rng.Range(-35f, 35f);
                Pos[i] = mouth + _rng.InSphere() * 0.006f;
                Age[i] = 0f;
                Life[i] = (wisp ? _rng.Range(1.8f, 2.6f) : _rng.Range(2.6f, 3.5f)) * (1f + 0.5f * (Cold - 1f));
                Rot[i] = _rng.Range(0f, 360f);
                Seed[i] = _rng.NextUInt();
                Size[i] = _size0[i];
                Alpha[i] = 0f;
                Shade[i] = 1f;
                Vel[i] = dir * _v0[i] + _inherit[i];
                Draw[i] = Vel[i];
                Fresh[i] = true;
            }
        }

        private void Step(float dt)
        {
            var draught = Count > 0 ? _draught.At(Pos[0], _time) : V3.Zero;
            var centre = V3.Zero;
            var weight = 0f;
            for (var i = 0; i < Count; i++)
            {
                if (!Fresh[i])
                {
                    Age[i] += dt;
                }

                var a = Age[i];
                var jet = _v0[i] * (float)Math.Pow(1f + a / _jetTau[i], -1.5);
                // warm breath rises once it has slowed, a few cm/s
                var rise = 0.035f * (1f - (float)Math.Exp(-a / 0.6f));
                // the jet's own shear stirs it from the start; the room's eddies take over as it slows
                var turb = (0.3f + 0.7f * SmokeMath.Edge(0.05f, 0.8f, a)) * _turbGain[i];
                var v = _dir[i] * jet + _inherit[i] * (float)Math.Exp(-a / 0.1f) + V3.Up * rise + _eddies.At(Pos[i], _time) * turb + draught;
                if (!Fresh[i])
                {
                    Pos[i] = Pos[i] + v * dt;
                }

                Vel[i] = v;
                Fresh[i] = false;
                // width: the jet spreads ~0.2 of the distance it travels, then diffusion
                var travelled = _v0[i] * _jetTau[i] * 2f * (1f - (float)Math.Pow(1f + a / _jetTau[i], -0.5));
                var sj = _size0[i] + 0.22f * travelled * _growth[i];
                var s = (float)Math.Sqrt(sj * sj + 0.0045f * a * _growth[i] * _growth[i]);
                Size[i] = s;
                var tau = _tau0[i] * (float)Math.Pow(_size0[i] / s, 1.6);
                var fadeIn = SmokeMath.Edge(0f, 0.04f, a);
                var fadeOut = 1f - SmokeMath.Edge(Life[i] * 0.45f, Life[i], a);
                Alpha[i] = SmokeMath.Opacity(tau) * fadeIn * fadeOut;
                Rot[i] += _spin[i] * dt * (float)Math.Exp(-a * 0.7f);
                Draw[i] = V3.ClampLength(v, 0.3f);
                if (!_wisp[i])
                {
                    centre = centre + Pos[i] * s;
                    weight += s;
                }
            }

            // the cloud lit as one body: puffs over its middle a little lighter, under it a little darker
            if (weight > 0f)
            {
                centre = centre * (1f / weight);
                var spread = 0.05f;
                for (var i = 0; i < Count; i++)
                {
                    spread = Math.Max(spread, Math.Abs(Pos[i].Y - centre.Y));
                }

                for (var i = 0; i < Count; i++)
                {
                    var h = Math.Max(-1f, Math.Min(1f, (Pos[i].Y - centre.Y) / spread));
                    Shade[i] = 1f + 0.1f * h;
                }
            }

            Compact();
        }
    }
}
