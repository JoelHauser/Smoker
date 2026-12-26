using System.Collections.Generic;
using UnityEngine;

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
        public const float PaperEnd = PropLayout.PaperEnd;
        private const float FrontZ = CigaretteArt.FrontMm * 0.001f;          // the burn line's middle past the paper's end
        private const float AshLength = PropLayout.AshLength;
        private readonly SmokableProfile _p;      // the cigarette, or the cigar this is
        private readonly float _k;                // its burning end against the cigarette's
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
        private Vector3 _canoeAxis = UMath.Vector3Right;
        private float _droopMax;                // a long ash bends toward the ground (deg at full length)
        private Vector3 _down = UMath.Vector3Down;   // the ground's direction in the cigarette's frame, smoothed
        private float _droop;
        private float _emberBase, _emberSeed, _emberU, _scorchU, _scorchV, _ashU, _ashTone;
        private readonly Quaternion _scorchRot, _emberRot, _ashRot;

        // the burning end's own meshes (CigaretteArt.Burn): rebuilt a few times a second as it burns, each step far too small
        // to see; one set per cigarette, handed on with it
        private BurnTip _tip;
        private int _shape;                     // this ash's (a new one after each fall)
        private int _burnSeed;

        // a cigar's foot catches bit by bit (CigarLight); a cigarette's is alight at once
        private float _share = 1f, _settled = 1f, _caughtAt, _leafShown = -1f;
        private bool _drawnOn;

        private CigarLight? Light => _settled < 1f ? new CigarLight(_share, _caughtAt, _burnSeed, _settled) : (CigarLight?)null;

        /// <summary>The tip (the end of the ash, or the paper end before the light) in the cigarette's frame: where
        /// smoke starts. Off the axis when the ash droops.</summary>
        public Vector3 TipLocal { get; private set; } = new Vector3 { x = 0f, y = 0f, z = PaperEnd };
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
        private bool _wasDrawing;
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
            _p = Smokable.Of(template);
            _k = _p.TipScale;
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

            _paperScale = template.Find("Paper")?.localScale ?? UMath.Vector3One;
            _ashScale = template.Find("Ash")?.localScale ?? UMath.Vector3One;
            _scorchRot = template.Find("Scorch")?.localRotation ?? UMath.QuaternionIdentity;
            _emberRot = template.Find("Ember")?.localRotation ?? UMath.QuaternionIdentity;
            _ashRot = template.Find("Ash")?.localRotation ?? UMath.QuaternionIdentity;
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

            CopyTo(b);
            return b;
        }

        /// <summary>Another cigarette's burn made this one's, laid on its renderers: the same paper burnt, ash, coal and char. MoveTo's
        /// hand-over, and the Overall tab's preview (PreviewSmoke) following the cigarette being smoked, every frame, with nothing of its own.</summary>
        public void CopyTo(CigaretteBurn b)
        {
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
            b._burnSeed = _burnSeed;
            b._shape = _shape;
            b._share = _share;
            b._settled = _settled;
            b._caughtAt = _caughtAt;
            b._drawnOn = _drawnOn;
            b._leafShown = -1f;             // (its own foot to tint)
            b._coal = _coal;
            b._ashStub = _ashStub;
            b.AshCap = AshCap;
            b._ashFrom = _ashFrom;
            b._everLit = _everLit;
            b._wasDrawing = _wasDrawing;
            b._litTime = _litTime;
            b.Burnt = Burnt;
            b.TipZ = TipZ;
            b.TipLocal = TipLocal;
            b.Apply();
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
            _ashStub = -1f;
            _everLit = false;
            _share = _settled = _p.IsCigar ? 0f : 1f;
            _drawnOn = false;
            _leafShown = -1f;

            var random = Random.state;
            Random.InitState((int)seed);
            // this cigarette's look, the same every time it is the one being smoked: how its ash builds and breaks, how unevenly it burns, its coal and char
            _ashFresh = Random.Range(0.25f, 0.45f);
            // (Joel 2026-12-04: "longer smoking sessions should give ash time to visibly accumulate". It grew 2.2 units (2.8 mm) per unit
            // burnt, ~5 mm over a whole cigarette; a real one holds about as much ash as paper burnt, a little shrunk: ~0.85 mm a mm.
            // 49 mm of paper: 14.9 units per unit burnt.)
            _ashGrowth = _p.AshGrowth > 0f ? _p.AshGrowth * Random.Range(0.92f, 1.08f) : Random.Range(12.5f, 16f);
            _breakAt = BreakLength();
            _ashVariant = Random.Range(0, CigaretteArt.AshVariants);
            _canoeMax = Random.value < 0.35f ? Random.Range(0.5f, 1.5f) : Random.Range(2.5f, 5f);
            _canoe = 0f;
            var phi = Random.Range(0f, Mathf.PI * 2f);
            _canoeAxis = new Vector3 { x = UMath.Cos(phi), y = UMath.Sin(phi), z = 0f };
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
            _turn = golden || _p.IsCigar ? 0f : Random.Range(-0.045f, 0.045f);
            var tip = Random.Range(0f, 360f);
            var tobacco = Random.Range(0.82f, 1.08f);
            Random.state = random;

            // the filter squeezed out of round by a tenth of a millimetre at most: the fingers' hold on it doesn't change
            foreach (var part in new[] { "Filter", "FilterStain", "Band" })
            {
                var t = _cigarette.Find(part);
                if (t != null)
                {
                    t.localScale = new Vector3 { x = t.localScale.x, y = t.localScale.y * (part == "Band" ? 1f : squeeze), z = t.localScale.z };
                }
            }

            // (a cigar's wrapper is one leaf: no tint of its own on the part that burns)
            var plain = golden || _p.IsCigar ? UMath.ColorWhite : new Color { r = level, g = level * (1f - warm * 0.4f), b = level * (1f - warm), a = 1f };
            Tint("Paper", plain, _turn);
            Tint("Filter", golden ? UMath.ColorWhite : new Color { r = level, g = level, b = level, a = 1f }, _turn);
            Tint("FilterStain", golden ? UMath.ColorWhite : new Color { r = level, g = level, b = level, a = 1f }, 0f);
            Tint("Tobacco", new Color { r = tobacco, g = tobacco, b = tobacco, a = 1f }, 0f);
            if (_tobacco != null)
            {
                _tobacco.localRotation = Quaternion.AngleAxis(tip, UMath.Vector3Forward);
            }

            _burnSeed = (int)(seed % 9973u) * 3 + 101;
            _shape = _ashVariant;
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
            var own = r.sharedMaterial != null && r.sharedMaterial.HasProperty(ColorId) ? r.sharedMaterial.GetColor(ColorId) : UMath.ColorWhite;
            _block.SetColor(ColorId, UMath.Mul(own, colour));
            _block.SetVector(MainTexSt, new Vector4 { x = 1f, y = 1f, z = turn, w = 0f });
            _block.SetVector(BumpMapSt, new Vector4 { x = 1f, y = 1f, z = turn, w = 0f });
            r.SetPropertyBlock(_block);
        }

        /// <summary>The ash came off (tapped or fell): the next one grows from a stub with a different shape and its own
        /// breaking length.</summary>
        private void NewAsh()
        {
            _ashFrom = Burnt;
            _ashStub = Random.Range(0.5f, 0.9f);        // a little stays on the coal (1.4-2.5 mm)
            _shape++;
            _breakAt = BreakLength();
            _ashU = Random.value;
            _droop = 0f;
            _tip?.Stale();
        }

        private float _ashStub = -1f;           // ash left after a tap or a fall (units); -1: the fresh ash of the light

        private float AshUnits => (_ashStub >= 0f ? _ashStub : _ashFresh) + _ashGrowth * UMath.Max(0f, Burnt - _ashFrom);

        /// <summary>The most ash this cigarette's holder allows (units): the cupped grip turns the lit end into the hand, a long ash would
        /// go through the palm. Set by the owner; infinity: no limit.</summary>
        public float AshCap { get; set; } = float.PositiveInfinity;

        /// <summary>Where it falls off by itself if never tapped (units; 10-17 mm: longer would hang unsupported).</summary>
        private float BreakLength() => UMath.Min(AshCap, _p.AshGrowth > 0f ? Random.Range(_p.AshBreakFrom, _p.AshBreakTo) : Random.Range(3.6f, 6.0f));

        /// <summary>Ash in mm past the coal, now.</summary>
        public float AshMm => _everLit ? AshUnits * AshLength * _k * 1000f : 0f;

        /// <summary>Enough has built up to be worth tapping off (a gesture's cue): most of the way to where it would fall.</summary>
        public bool AshWantsTap => _everLit && Burnt - _ashFrom > 0.1f &&
                                   AshUnits >= (_p.IsCigar ? 0.42f * _breakAt : UMath.Max(1.6f, UMath.Min(AshCap, _breakAt) * 0.62f));      // (a cigar's: 10-14 mm, about a minute's)

        /// <summary>Debug: the parts' live sizes, to compare consecutive smokes.</summary>
        public string Describe() =>
            $"root local {_cigarette.localScale:F3} lossy {_cigarette.lossyScale:F3}, paper {(_paper != null ? _paper.localScale.z : -1f):F3} " +
            $"(prefab {_paperScale.z:F3}), ash {(_ash != null ? _ash.localScale.z : -1f):F3} (prefab {_ashScale.z:F3}), " +
            $"ember {(_ember != null && _ember.gameObject.activeSelf ? "on" : "off")}, burnt {Burnt:F2}";

        /// <summary>Burns down with the smoke (BurnPace): the length left depends on the share of the smoke that has passed, not
        /// on its duration; drags run a little ahead.</summary>
        public void Update(float dt, bool lit, bool drawing, float secondsLeft, Vector3 handVelocity, bool lighting = false)
        {
            if (lit && !_everLit && _share < 1f)
            {
                // the flame is under it and licks up the near side: there first, where the eye can follow it round
                var eye = Camera.main;
                var near = eye != null ? UMath.Normalized((UMath.Sub(eye.transform.position, _cigarette.TransformPoint(TipLocal)))) : UMath.Vector3Zero;
                var under = _cigarette.InverseTransformDirection(UMath.Add(UMath.Vector3Down, near));
                _caughtAt = UMath.Atan2(under.y, under.x) / (2f * Mathf.PI);
            }

            _everLit |= lit;
            if (lit && _share < 1f)
            {
                _drawnOn |= drawing;
                _share = CigarLight.Next(_share, dt, drawing, _drawnOn);
            }
            else if (lit)
            {
                _settled = UMath.Min(1f, _settled + dt / CigarLight.SettleTime(_litTime + secondsLeft));
            }

            if (lit && secondsLeft > 0f && dt > 0f && _share >= 1f)     // (a cigar keeps its length until all of its foot is alight)
            {
                _litTime += dt;
                Burnt = BurnPace.Next(Burnt, _p.MaxBurn, dt, drawing, _litTime, secondsLeft);
            }

            // a drag flares the coal (air pulled through it) and it cools off slowly: EmberResponse's two smooth stages
            _coal.Step(lit && drawing, dt, lighting ? EmberResponse.LightingCoolTau : EmberResponse.CoolTau);
            if (lit && dt > 0f)
            {
                // left alone the burn runs ahead on one side; a drag pulls the whole coal round and evens it out
                _canoe = drawing
                    ? UMath.MoveTowards(_canoe, _canoeMax * 0.25f, dt * 2.5f)
                    : UMath.MoveTowards(_canoe, _canoeMax, dt * 0.35f);

                // a long ash bends toward the ground (the ground's direction smoothed, so turning the hand eases it round)
                var down = _cigarette.InverseTransformDirection(UMath.Vector3Down);
                down.z = 0f;
                if (UMath.SqrMagnitude(down) > 1e-6f)
                {
                    _down = Vector3.Slerp(_down, UMath.Normalized(down), 1f - UMath.Exp(-dt * 3f));
                }

                var bend = _droopMax * UMath.SmoothStep(0f, 1f, (AshUnits - 1.2f) / 2.5f);
                _droop = UMath.MoveTowards(_droop, bend, dt * 4f);

                // now and then, just after a drag, a flake lets go of a longish ash (its own steady chance, not a timer)
                if (_wasDrawing && !drawing && AshUnits > 2.5f && Random.value < 0.22f)
                {
                    FallingAsh.Flake(_cigarette, TipLocal, handVelocity, _ashTone);
                }

                _wasDrawing = drawing;

                // never tapped: it drops off by itself once long enough (not mid-drag: the lips would be on it)
                if (!drawing && Burnt - _ashFrom > 0.08f && AshUnits >= UMath.Min(_breakAt, AshCap))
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
                if (r == null || other == null)
                {
                    continue;
                }

                // SPT 5: Renderer.HasPropertyBlock has no native function on 1.3.5; an empty block read back means the part has
                // none, and copying it would wipe the copy's own (4.1 skipped those parts the same way)
                r.GetPropertyBlock(block);
                if (block.isEmpty)
                {
                    continue;
                }

                other.SetPropertyBlock(block);
            }
        }

        /// <summary>A cigar's foot, darker as it is warmed and catches.</summary>
        private void Char()
        {
            var leaf = !_everLit ? 1f : Light?.Leaf ?? 0.2f;
            if (UMath.Abs(leaf - _leafShown) > 0.004f)
            {
                _leafShown = leaf;
                Tint("Tobacco", new Color { r = leaf, g = leaf, b = leaf, a = 1f }, 0f);
            }
        }

        /// <summary>The leaf the light takes back from a cigar's foot, m: as much as its coal and first ash stand past the leaf's end, so the
        /// cigar is no longer lit than it was unlit. Given back over the smoke: the butt is the length it always was.</summary>
        private float TakenByLight() => !_p.IsCigar || !_everLit ? 0f
            : LightTakes(_k, _ashFresh, Light?.Out ?? 1f, Burnt / _p.MaxBurn);

        internal static float LightTakes(float scale, float ashFresh, float share, float smoked) =>
            scale * (FrontZ + AshLength * ashFresh) * share * (1f - UMath.Clamp01(smoked));

        private void Apply()
        {
            var paper = _p.BurnLength * (1f - Burnt) - TakenByLight();
            var left = paper / _p.BurnLength;
            var end = _p.BurnStart + paper;
            if (_paper != null)
            {
                _paper.localPosition = new Vector3 { x = 0f, y = 0f, z = _p.BurnStart + paper * 0.5f };
                _paper.localScale = new Vector3 { x = _paperScale.x, y = _paperScale.y, z = _paperScale.z * left };
            }

            if (_tobacco != null)
            {
                _tobacco.localPosition = new Vector3 { x = 0f, y = 0f, z = end };
            }

            var ash = AshLength * AshUnits;
            // the burn line tilts with the uneven burn (char, coal and the ash's base together); the ash bends at its
            // base toward the ground on top of that
            var canoe = Quaternion.AngleAxis(_everLit ? _canoe : 0f, _canoeAxis);
            // the ash bends along its length, its foot staying on the coal: the meshes carry that (the char's, the coal's and the
            // ash's are all in the paper end's frame)
            var bend = ash * UMath.Sin(_droop * Mathf.Deg2Rad);
            if (_everLit)
            {
                if (_tip == null)
                {
                    _tip = BurnTip.On(_cigarette);
                }

                _tip.Set(Burnt, ash, bend, _down, _burnSeed, _shape, Light, _p.IsCigar);
            }

            if (_p.IsCigar)
            {
                Char();
            }

            var at = new Vector3 { x = 0f, y = 0f, z = end };
            if (_ash != null)
            {
                _ash.localPosition = at;
                _ash.localRotation = canoe * _ashRot;
                _ash.localScale = _ashScale;
            }

            if (_scorch != null)
            {
                _scorch.localPosition = at;
                _scorch.localRotation = canoe * _scorchRot;
            }

            if (_ember != null)
            {
                _ember.localPosition = at;
                _ember.localRotation = canoe * _emberRot;
            }

            var grown = Light is CigarLight l ? l.Out : 1f;
            TipLocal = _everLit ? UMath.Add(at, UMath.Mul(canoe * (UMath.Add(new Vector3 { x = 0f, y = 0f, z = (FrontZ + ash) * grown + SmokeOffset }, UMath.Mul(_down, bend))), _k)) : at;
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
                // (its first half goes from white paper to brown: a cigar's leaf is brown already, so it takes the rest)
                var half = _p.IsCigar;
                _block.SetVector(MainTexSt, new Vector4 { x = 1f, y = half ? 0.5f : 1f, z = _scorchU + Burnt * 0.3f, w = half ? 0.5f : _scorchV });
                _scorchRenderer.SetPropertyBlock(_block);
            }

            // the paper is shortened by scaling it: crop its texture to match (v from the filter joint) instead of squashing
            // it, so the print, the seam and the laid lines keep their size as it burns
            if (_paperRenderer != null)
            {
                _paperRenderer.GetPropertyBlock(_block);
                _block.SetVector(MainTexSt, new Vector4 { x = 1f, y = left * _p.BurnVLength, z = _turn, w = _p.BurnV });
                // the golden paper's engraving is in its normal map: the game's shader may tile that on its own
                _block.SetVector(BumpMapSt, new Vector4 { x = 1f, y = left * _p.BurnVLength, z = _turn, w = _p.BurnV });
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
                _block.SetColor(EmissionId, UMath.Mul(UMath.ColorWhite, ((0.06f + 2.6f * glow) * brightness)));
                _block.SetColor(ColorId, new Color { r = _ashTone, g = _ashTone, b = _ashTone * 0.98f, a = 1f });
                // (its map is laid at its real size from the coal up)
                _block.SetVector(MainTexSt, new Vector4 { x = 1f, y = 1f, z = _ashU, w = 0f });
                _ashRenderer.SetPropertyBlock(_block);
            }

            if (_emberRenderer != null)
            {
                // the coal's own slow breathing (a few % either way), on top of the glow of a drag
                var breathe = 1f + 0.28f * (Mathf.PerlinNoise(_emberSeed, t * 0.45f) - 0.5f);
                // while drawn on it flickers as the air pulls through, and its colour warms from red-orange to orange-
                // yellow: a drag reads as the coal flaring, not a red lamp getting brighter
                var flicker = 1f + 0.22f * glow * (Mathf.PerlinNoise(_emberSeed + 5f, t * 9f) - 0.5f);
                var warm = new Color { r = 1f, g = UMath.Lerp(1f, 1.35f, glow), b = UMath.Lerp(1f, 1.6f, glow), a = 1f };
                _emberRenderer.GetPropertyBlock(_block);
                _block.SetColor(EmissionId, UMath.Mul(warm, (EmberResponse.Emission(_emberBase, glow, brightness) * breathe * flicker * (1f + 0.8f * (1f - _share)))));     // (catching: hotter than it rests)
                _block.SetVector(MainTexSt, new Vector4 { x = 1f, y = 1f, z = _emberU + Burnt * 0.6f, w = 0f });
                _emberRenderer.SetPropertyBlock(_block);
            }
        }
    }
}
