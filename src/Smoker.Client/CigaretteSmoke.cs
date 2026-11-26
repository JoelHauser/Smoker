using UnityEngine;
using UnityEngine.Rendering;

namespace Smoker.Client
{
    /// <summary>Smoke from a cigarette's lit tip. Not parented: its owner feeds it the tip's final position each frame
    /// (from onBeforeRender; Unity emits particles before EFT places the first-person rig), each particle starts
    /// exactly there, and what is already out drifts in the world on its own, never with the hand.
    ///
    /// Two layers. The thread: particles joined into a thin ribbon (Unity's ribbon trails), so the smoke reads as one
    /// continuous strand that rises, is curled by noise growing with age, widens and fades, instead of a row of
    /// puffs; the particles themselves are not drawn. The wisps: a few faint billboards that only show once the
    /// strand has spread, for the soft breakup at the top. A ribbon joins every particle of its system, so a pause
    /// in the stream (a drag, the cigarette hidden) starts the next stretch in another thread system instead of
    /// drawing a straight line from the old smoke to the new.
    ///
    /// Volume (Joel, 2026-11-25: "more volumetric smoke wisps"): two strands per stream, emitted on a slow helix round
    /// each other, so they twist apart and cross as they rise and show parallax from any side instead of one flat line;
    /// the strand texture is shaded across like a round filament; the breakup wisps are the exhale's lumpy puff
    /// texture, stretched along their drift, so the top of the column curls in sheets.</summary>
    internal sealed class CigaretteSmoke
    {
        private const int Threads = 3;
        private readonly GameObject _root;
        private readonly ParticleSystem[] _threads;
        private readonly ParticleSystem[] _twins;            // each thread's second strand, wound round it
        private readonly ParticleSystem _wisps;
        private int _thread;
        private bool _gap = true;
        private float _carry, _wispCarry;
        private Vector3 _last;
        private bool _hasLast;
        private float _clock;
        private readonly float _seed = Random.Range(0f, 100f);
        private readonly SmokeLight _light = new SmokeLight();

        private CigaretteSmoke(GameObject root, ParticleSystem[] threads, ParticleSystem[] twins, ParticleSystem wisps)
        {
            _root = root;
            _threads = threads;
            _twins = twins;
            _wisps = wisps;
        }

        public bool Alive => _root != null;

        public static CigaretteSmoke Create(string name, Material material)
        {
            if (material == null)
            {
                return null;
            }

            var root = new GameObject(name);
            var ribbon = CigaretteLook.RibbonMaterial(material);
            var threads = new ParticleSystem[ribbon != null ? Threads : 0];
            var twins = new ParticleSystem[threads.Length];
            for (var i = 0; i < threads.Length; i++)
            {
                threads[i] = Thread(root.transform, ribbon, i, 1f);
                twins[i] = Thread(root.transform, ribbon, Threads + i, 0.7f);
            }

            var wisps = Wisps(root.transform, CigaretteLook.WispMaterial(material) ?? material);
            return new CigaretteSmoke(root, threads, twins, wisps);
        }

        private static ParticleSystem NewSystem(Transform parent, string name, out ParticleSystemRenderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.SetActive(false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var emission = ps.emission;
            emission.enabled = false;               // emitted by hand, at the tip
            var shape = ps.shape;
            shape.enabled = false;
            renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return ps;
        }

        private static ParticleSystem Thread(Transform parent, Material ribbon, int index, float width)
        {
            var ps = NewSystem(parent, "Thread" + index, out var renderer);
            var main = ps.main;
            // one lifetime for all: a ribbon joins particles in age order, and mixed lifetimes would cut it short
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.0032f * width, 0.0046f * width);
            main.gravityModifier = -0.008f;
            main.maxParticles = 220;

            var noise = ps.noise;
            noise.enabled = true;
            // calm low down, curling more as it rises: the strand stays a line near the tip and breaks into loops above
            noise.strength = new ParticleSystem.MinMaxCurve(0.32f, new AnimationCurve(new Keyframe(0f, 0.02f), new Keyframe(0.25f, 0.18f),
                new Keyframe(0.6f, 0.6f), new Keyframe(1f, 1f)));
            noise.frequency = 3.2f;
            noise.scrollSpeed = 0.35f;
            noise.octaveCount = 2;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = 0.14f;
            slow.dampen = 0.05f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            // a few mm at the tip, spreading to a couple of cm before it fades
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1.6f), new Keyframe(1f, 6f)));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.88f, 0.9f, 0.94f), 0f), new GradientColorKey(new Color(0.8f, 0.81f, 0.84f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.035f), new GradientAlphaKey(0.75f, 0.35f), new GradientAlphaKey(0.3f, 0.7f),
                        new GradientAlphaKey(0f, 1f) });
            color.color = g;

            var trails = ps.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.Ribbon;
            trails.ribbonCount = 1;
            trails.inheritParticleColor = true;
            trails.sizeAffectsWidth = true;
            trails.widthOverTrail = 1f;
            trails.textureMode = ParticleSystemTrailTextureMode.Stretch;

            renderer.renderMode = ParticleSystemRenderMode.None;    // only the ribbon is drawn
            renderer.trailMaterial = ribbon;
            ps.gameObject.SetActive(true);
            ps.Play();
            return ps;
        }

        private static ParticleSystem Wisps(Transform parent, Material material)
        {
            var ps = NewSystem(parent, "Wisps", out var renderer);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.016f, 0.028f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.007f;
            main.maxParticles = 120;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.3f, new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.35f, 0.5f), new Keyframe(1f, 1f)));
            noise.frequency = 3.2f;          // the same field as the threads (same frequency and scroll): they move together
            noise.scrollSpeed = 0.35f;
            noise.octaveCount = 2;
            noise.damping = true;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var slow = ps.limitVelocityOverLifetime;
            slow.enabled = true;
            slow.limit = 0.14f;
            slow.dampen = 0.05f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.4f, 0.9f), new Keyframe(1f, 2.2f)));

            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            // invisible where the thread is still a line; they show where it spreads and breaks up
            g.SetKeys(new[] { new GradientColorKey(new Color(0.86f, 0.88f, 0.92f), 0f), new GradientColorKey(new Color(0.78f, 0.79f, 0.82f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0f, 0.18f), new GradientAlphaKey(1f, 0.45f), new GradientAlphaKey(0f, 1f) });
            color.color = g;

            // drawn out along their drift: curling sheets, not round dots
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.35f;
            renderer.lengthScale = 1.3f;
            renderer.sharedMaterial = material;
            renderer.minParticleSize = 0f;
            renderer.maxParticleSize = 0.3f;
            renderer.sortMode = ParticleSystemSortMode.YoungestInFront;
            ps.gameObject.SetActive(true);
            ps.Play();
            return ps;
        }

        /// <summary>One frame of smoke from `tip` (world, as rendered). rate: thread particles per second (0: a pause,
        /// the strand breaks); density scales the opacity; handVelocity is the tip's own velocity, of which the smoke
        /// keeps a little.</summary>
        public void Feed(Vector3 tip, Vector3 handVelocity, float dt, float rate, float density)
        {
            if (_root == null)
            {
                return;
            }

            if (dt <= 0f || rate <= 0f)
            {
                Break();
                return;
            }

            _clock += dt;
            if (_gap)
            {
                // start this stretch in the thread system with the least smoke still out (the oldest stretch)
                _gap = false;
                _hasLast = false;
                var best = _thread;
                var fewest = int.MaxValue;
                for (var i = 0; i < _threads.Length; i++)
                {
                    var j = (_thread + 1 + i) % _threads.Length;
                    var n = _threads[j] != null ? _threads[j].particleCount : int.MaxValue;
                    if (n < fewest)
                    {
                        fewest = n;
                        best = j;
                    }
                }

                _thread = best;
            }

            var tint = _light.Tint(tip);
            // a slow breath of variation in how thick the stream is, so it thins and thickens on its own
            var pulse = 0.7f + 0.6f * Mathf.PerlinNoise(_clock * 0.6f, _seed);
            var thread = _threads.Length > 0 ? _threads[_thread] : null;
            var twin = _twins.Length > 0 ? _twins[_thread] : null;
            _carry += dt * rate * Mathf.Lerp(0.85f, 1.15f, Mathf.PerlinNoise(_clock * 1.3f, _seed + 7.7f));
            _wispCarry += dt * rate * 0.3f;
            var count = (int)_carry;
            var wisps = (int)_wispCarry;
            _carry -= count;
            _wispCarry -= wisps;
            var from = _hasLast && (tip - _last).sqrMagnitude < 0.04f ? _last : tip;
            var carried = Vector3.ClampMagnitude(handVelocity * 0.12f, 0.08f);
            // a slow sideways sway of the whole stream (a draught), so successive cigarettes don't rise identically
            var sway = new Vector3(Mathf.PerlinNoise(_clock * 0.25f, _seed + 3f) - 0.5f, 0f, Mathf.PerlinNoise(_clock * 0.25f, _seed + 9f) - 0.5f) * 0.03f;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (var i = 0; i < count; i++)
            {
                // spread along this frame's path, so a moving hand leaves a continuous trail
                p.position = Vector3.Lerp(from, tip, (i + 1f) / count);
                p.velocity = Vector3.up * Random.Range(0.045f, 0.06f) + carried + sway + Random.insideUnitSphere * 0.003f;
                var a = Mathf.Clamp01(Random.Range(0.18f, 0.3f) * density * pulse);
                // the two strands wound round each other: a slow helix, opposite sides, drifting apart as they rise
                var ang = (_clock + i * dt / Mathf.Max(1, count)) * 6.5f;
                var round = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                var basePos = p.position;
                var baseVel = p.velocity;
                p.position = basePos + round * 0.0012f;
                p.velocity = baseVel + round * 0.0045f;
                p.startColor = new Color(tint, tint, tint, a);
                if (thread != null)
                {
                    thread.Emit(p, 1);
                }

                p.position = basePos - round * 0.0012f;
                p.velocity = baseVel - round * 0.0045f;
                p.startColor = new Color(tint * 0.92f, tint * 0.92f, tint * 0.92f, a * 0.7f);
                if (twin != null)
                {
                    twin.Emit(p, 1);
                }
            }

            for (var i = 0; i < wisps && _wisps != null; i++)
            {
                p.position = tip + Random.insideUnitSphere * 0.001f;
                p.velocity = Vector3.up * Random.Range(0.04f, 0.06f) + carried + sway + Random.insideUnitSphere * 0.006f;
                p.startColor = new Color(tint, tint, tint, Mathf.Clamp01(Random.Range(0.05f, 0.1f) * density * pulse));
                _wisps.Emit(p, 1);
            }

            _last = tip;
            _hasLast = true;
        }

        /// <summary>A pause: the next smoke starts a new strand.</summary>
        public void Break()
        {
            _hasLast = false;
            _gap = true;
        }

        /// <summary>Stop making smoke, let what is out fade, then go.</summary>
        public void Retire(float after = 4f)
        {
            if (_root != null)
            {
                Object.Destroy(_root, after);
            }
        }

        public void DestroyNow()
        {
            if (_root != null)
            {
                Object.Destroy(_root);
            }
        }
    }

    /// <summary>How brightly lit the air around a point is, from the scene's light probes, so unlit smoke particles
    /// don't glow white in a dark room. Sampled a few times a second; 1 where there are no probes.</summary>
    internal sealed class SmokeLight
    {
        private static readonly Vector3[] Directions = { Vector3.up, Vector3.down, Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
        private readonly Color[] _results = new Color[6];
        private float _at = -10f;
        private float _tint = 1f;
        private bool _failed;

        public float Tint(Vector3 position)
        {
            if (_failed || Time.time - _at < 0.3f)
            {
                return _tint;
            }

            _at = Time.time;
            try
            {
                LightProbes.GetInterpolatedProbe(position, null, out SphericalHarmonicsL2 sh);
                sh.Evaluate(Directions, _results);
                var sum = 0f;
                foreach (var c in _results)
                {
                    sum += 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
                }

                var lum = sum / _results.Length;
                // no probes: all zero; keep full brightness
                var target = lum <= 1e-4f ? 1f : Mathf.Clamp(Mathf.Sqrt(lum) * 1.5f, 0.28f, 1f);
                _tint = Mathf.Lerp(_tint, target, 0.5f);
            }
            catch
            {
                _failed = true;
                _tint = 1f;
            }

            return _tint;
        }
    }
}
