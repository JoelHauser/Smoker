using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Smoker.Client
{
    /// <summary>The PMC's exhale: a soft cloud with depth, from particles (the game's legacy alpha-blended particle
    /// shader; nothing volumetric is rendered). The shipped burst stacked into an opaque white ball; pass 5's thin
    /// plume read flat. Here one breath is ~25 lumpy, low-alpha puffs that leave the mouth fast and small, are
    /// strongest at the start of the breath, slow down quickly and expand 6-7x while turning slowly and riding a
    /// broad noise field: overlapping puffs of uneven density make the inner movement, the noise curls and breaks
    /// them up, and they thin out over 2.5-3.5 s. A few smaller, denser wisps give it detail.
    ///
    /// World space and unparented (the breath stays where it was breathed, the hands don't carry it); emitted from
    /// onBeforeRender at the mouth as rendered. Each frame, puffs close to the camera fade (walking into your own
    /// smoke, or a puff still at the lips), and the renderer caps a puff's screen size, so nothing fills the view or
    /// overdraws. Tinted by the surrounding light like the tip smoke.
    ///
    /// Volume (Joel, 2026-11-25: soft 3D wisps, not flat cards): each puff is one of four different billows from a
    /// sheet (CigaretteArt.PuffSheet) shaded as a lit volume (bright top, its thick underside in its own shadow), and
    /// barely turns, so the light stays on top; across the cloud, puffs high and in front are lighter than those low
    /// and behind; and a few thin strands (per-particle trails riding the same noise field) curl out of the breath
    /// and trail off its edges.</summary>
    internal sealed class ExhaleFx : MonoBehaviour
    {
        private ParticleSystem _ps, _strands;
        private float _strandCarry;
        private Transform _head;
        private Vector3 _mouth;
        private float _breathAt = -10f, _length, _carry, _strength = 1f;
        private Vector3 _lastHead;
        private bool _hasHead;
        private Vector3 _headVelocity;
        private ParticleSystem.Particle[] _particles = new ParticleSystem.Particle[96];
        private Dictionary<uint, Color32> _base = new Dictionary<uint, Color32>();
        private Dictionary<uint, Color32> _live = new Dictionary<uint, Color32>();
        private readonly SmokeLight _light = new SmokeLight();
        private static Camera _camera;

        public static ExhaleFx Create(Material puff, Material ribbon = null)
        {
            if (puff == null)
            {
                return null;
            }

            var go = new GameObject("SmokerExhaleCloud");
            go.SetActive(false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 3.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);    // the shading's light stays on top
            main.gravityModifier = -0.012f;           // warm breath rises a little once it has slowed
            main.maxParticles = 90;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.35f, new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.3f, 0.45f), new Keyframe(1f, 1f)));
            noise.frequency = 1.4f;                   // broad eddies: the cloud folds rather than jitters
            noise.scrollSpeed = 0.25f;
            noise.octaveCount = 2;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = 0.06f;
            slow.dampen = 0.1f;                      // the breath's push dies within half a second

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.15f, 2.6f),
                new Keyframe(0.5f, 4.6f), new Keyframe(1f, 6.5f)));

            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);

            // one billow of the sheet per puff, kept for its life
            var sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = CigaretteArt.PuffTiles;
            sheet.numTilesY = CigaretteArt.PuffTiles;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, CigaretteArt.PuffTiles * CigaretteArt.PuffTiles - 0.01f);
            sheet.cycleCount = 1;

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.9f, 0.89f, 0.88f), 0f), new GradientColorKey(new Color(0.8f, 0.82f, 0.86f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(0.7f, 0.3f), new GradientAlphaKey(0.35f, 0.65f),
                        new GradientAlphaKey(0f, 1f) });
            color.color = g;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = puff;
            renderer.minParticleSize = 0f;
            renderer.maxParticleSize = 0.22f;        // of the screen: a puff near the eye never covers the view
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var fx = go.AddComponent<ExhaleFx>();
            fx._ps = ps;
            if (ribbon != null)
            {
                fx._strands = Strands(go.transform, ribbon);
            }

            go.SetActive(true);
            ps.Play();
            return fx;
        }

        /// <summary>The breath's thin strands: particles that are not drawn themselves, each leaving a short ribbon
        /// trail (the tip smoke's round-shaded strand texture) as it rides the cloud's noise field, so curls of smoke
        /// wind through and off the edges of the billows.</summary>
        private static ParticleSystem Strands(Transform parent, Material ribbon)
        {
            var go = new GameObject("SmokerExhaleStrands");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.3f);
            main.gravityModifier = -0.01f;
            main.maxParticles = 24;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var noise = ps.noise;
            noise.enabled = true;
            // the cloud's field (same frequency and scroll), stronger: the strands curl where the billows fold
            noise.strength = new ParticleSystem.MinMaxCurve(0.6f, new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(0.3f, 0.6f), new Keyframe(1f, 1f)));
            noise.frequency = 1.4f;
            noise.scrollSpeed = 0.25f;
            noise.octaveCount = 2;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = 0.08f;
            slow.dampen = 0.08f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.4f, 1.8f), new Keyframe(1f, 3.5f)));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.92f, 0.91f, 0.9f), 0f), new GradientColorKey(new Color(0.82f, 0.84f, 0.88f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.6f, 0.45f), new GradientAlphaKey(0f, 1f) });
            color.color = g;

            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            var trails = ps.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.lifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.45f);    // of the particle's life: a short curl behind it
            trails.minVertexDistance = 0.004f;
            trails.inheritParticleColor = true;
            trails.sizeAffectsWidth = true;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.15f)));
            trails.colorOverTrail = new ParticleSystem.MinMaxGradient(fade);
            trails.textureMode = ParticleSystemTrailTextureMode.Stretch;
            trails.dieWithParticles = false;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.None;     // only the trails are drawn
            renderer.trailMaterial = ribbon;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            go.SetActive(true);
            ps.Play();
            return ps;
        }

        /// <summary>Breathe out now from `mouth` (in `head`'s frame), for about a second.</summary>
        /// <summary>A breath out from the mouth. strength below 1: a small mouth puff (the lighting draws), shorter,
        /// fewer and slower puffs.</summary>
        public void Breathe(Transform head, Vector3 mouth, float strength = 1f)
        {
            _head = head;
            _mouth = mouth;
            _breathAt = Time.time;
            _strength = Mathf.Clamp(strength, 0.1f, 1f);
            _length = Random.Range(0.9f, 1.3f) * Mathf.Lerp(0.45f, 1f, _strength);
            _carry = 0f;
        }

        private void OnEnable() => Application.onBeforeRender += Frame;

        private void OnDisable() => Application.onBeforeRender -= Frame;

        private void Frame()
        {
            if (_ps == null)
            {
                return;
            }

            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
            }

            Emit();
            if (_ps.particleCount > 0)
            {
                FadeNearCamera();
            }
            else if (_base.Count > 0)
            {
                _base.Clear();
            }
        }

        private void Emit()
        {
            var dt = Time.deltaTime;
            if (_head == null)
            {
                _hasHead = false;
                return;
            }

            var pos = _head.position;
            if (_hasHead && dt > 0f)
            {
                _headVelocity = Vector3.Lerp(_headVelocity, (pos - _lastHead) / dt, 0.5f);
            }

            _lastHead = pos;
            _hasHead = true;
            var u = (Time.time - _breathAt) / _length;
            if (u < 0f || u > 1f || dt <= 0f)
            {
                return;
            }

            // strongest just after the breath starts, tailing off
            var rate = 72f * _strength * (u < 0.1f ? u / 0.1f : Mathf.Exp(-(u - 0.1f) * 3.2f));
            _carry += rate * dt;
            var count = (int)_carry;
            _carry -= count;
            // a strand for every ~4 puffs (fewer in a small mouth puff)
            _strandCarry += rate * dt * 0.25f * _strength;
            var strands = _strands != null ? (int)_strandCarry : 0;
            _strandCarry -= strands;
            if (count <= 0 && strands <= 0)
            {
                return;
            }

            var mouth = _head.TransformPoint(_mouth + new Vector3(0f, 0f, 0.03f));
            var look = Quaternion.AngleAxis(20f, _head.right) * _head.forward;     // out and a little down
            var tint = _light.Tint(mouth);
            var carry = Vector3.ClampMagnitude(_headVelocity * 0.7f, 3f);
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (var i = 0; i < count; i++)
            {
                var wisp = Random.value < 0.3f;
                var dir = Quaternion.AngleAxis(Random.Range(0f, 360f), look) * Quaternion.AngleAxis(Random.Range(0f, 13f), _head.right) * look;
                p.position = mouth + Random.insideUnitSphere * 0.006f;
                p.velocity = dir * (Mathf.Lerp(1.1f, 0.4f, u) * Mathf.Lerp(0.5f, 1f, _strength) * Random.Range(0.8f, 1.2f)) + carry;
                p.startSize = wisp ? Random.Range(0.014f, 0.022f) : Random.Range(0.028f, 0.045f);
                var a = wisp ? Random.Range(0.12f, 0.18f) : Random.Range(0.06f, 0.11f);
                p.startColor = new Color(tint, tint, tint, a);
                _ps.Emit(p, 1);
            }

            for (var i = 0; i < strands; i++)
            {
                var dir = Quaternion.AngleAxis(Random.Range(0f, 360f), look) * Quaternion.AngleAxis(Random.Range(6f, 20f), _head.right) * look;
                p.position = mouth + Random.insideUnitSphere * 0.008f;
                p.velocity = dir * (Mathf.Lerp(1.2f, 0.5f, u) * Mathf.Lerp(0.5f, 1f, _strength) * Random.Range(0.9f, 1.3f)) + carry;
                p.startSize = Random.Range(0.004f, 0.007f);
                p.startColor = new Color(tint, tint, tint, Random.Range(0.16f, 0.26f));
                _strands.Emit(p, 1);
            }
        }

        /// <summary>Puffs within ~30 cm of the camera fade out, and more so the larger they are for their distance (a
        /// big quad right at the eye is what reads as a flat white sheet). And the cloud shaded as one volume: puffs
        /// above the cloud's middle and nearer the eye lighter, those below and behind darker (up to ~+-12%), so the
        /// overlapping billows read as one lit body rather than equal cards.</summary>
        private void FadeNearCamera()
        {
            if (_camera == null)
            {
                return;
            }

            if (_particles.Length < _ps.main.maxParticles)
            {
                _particles = new ParticleSystem.Particle[_ps.main.maxParticles];
            }

            var n = _ps.GetParticles(_particles);
            var eye = _camera.transform.position;
            var view = _camera.transform.forward;
            // the cloud's middle and spread, weighted by size (the big billows are the body)
            var centre = Vector3.zero;
            var weight = 0f;
            for (var i = 0; i < n; i++)
            {
                var w = _particles[i].GetCurrentSize(_ps);
                centre += _particles[i].position * w;
                weight += w;
            }

            centre = weight > 0f ? centre / weight : eye + view;
            var spread = 0.05f;
            for (var i = 0; i < n; i++)
            {
                spread = Mathf.Max(spread, (_particles[i].position - centre).magnitude);
            }

            for (var i = 0; i < n; i++)
            {
                var p = _particles[i];
                var seed = p.randomSeed;
                if (!_base.TryGetValue(seed, out var b))
                {
                    b = p.startColor;      // first sight of this puff: its colour as emitted
                }

                _live[seed] = b;

                var d = Vector3.Distance(p.position, eye);
                var size = p.GetCurrentSize(_ps);
                var near = Mathf.SmoothStep(0f, 1f, (d - 0.1f) / 0.22f);
                var bulk = Mathf.Clamp01(1.6f - size / Mathf.Max(d, 0.01f));
                var off = p.position - centre;
                var height = Mathf.Clamp(Vector3.Dot(off, Vector3.up) / spread, -1f, 1f);
                var depth = Mathf.Clamp(Vector3.Dot(off, view) / spread, -1f, 1f);     // + behind the middle
                var shade = Mathf.Clamp(1f + 0.12f * height - 0.08f * depth, 0.8f, 1.12f);
                p.startColor = new Color32((byte)Mathf.Clamp(b.r * shade, 0f, 255f), (byte)Mathf.Clamp(b.g * shade, 0f, 255f),
                    (byte)Mathf.Clamp(b.b * shade, 0f, 255f), (byte)Mathf.Clamp(b.a * near * bulk, 0f, 255f));
                _particles[i] = p;
            }

            _ps.SetParticles(_particles, n);
            // keep only the puffs still alive
            (_base, _live) = (_live, _base);
            _live.Clear();
        }
    }
}
