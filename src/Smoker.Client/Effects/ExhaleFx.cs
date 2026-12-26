using UnityEngine;

namespace Smoker.Client
{
    /// <summary>The PMC's exhale. The motion is BreathCloud (SmokeSim.cs: plain C#, the same code the offline renderer
    /// runs): a jet from the lips at ~1.6 m/s that slows as (1 + t/tau)^-1.5 (most of its ~25 cm reach in the first
    /// 0.2 s), rises a few cm/s once slow, is stirred by a divergence-free eddy field that grows in as the jet dies,
    /// and spreads and thins (opacity from the smoke spread over a growing area) over ~3 s. Two kinds of particle ride
    /// the same air: soft billows (one of four irregular soft shapes, any rotation) and small soft wisps stretched along
    /// the flow, which trace curls at the edges and in the wake.
    ///
    /// 2026-11-26 rework (Joel: "smoke still looks unnatural"): the billows had lighting baked in from above, so they
    /// could barely turn and the same four lumpy cauliflower shapes repeated; they expanded 6.5x on a fixed curve while
    /// keeping a flat alpha curve, so near the lips ~25 stacked into a bright ball; Unity's velocity limit stopped the
    /// breath dead after ~10 cm; ribbon strands rode Unity's (not divergence-free) noise and read as flat strips.
    ///
    /// World space and unparented (the breath stays where it was breathed, the hands don't carry it); emitted from
    /// onBeforeRender at the mouth as rendered. Smoke close to the eye fades. Tinted by the light around it.</summary>
    internal sealed class ExhaleFx : MonoBehaviour
    {
        private ParticleSystem _bodies, _wisps;
        private BreathCloud _cloud;
        private Transform _head;
        private Vector3 _mouth;
        private Vector3 _lastHead, _headVelocity;
        private bool _hasHead, _drawn;
        private ParticleSystem.Particle[] _bodyOut, _wispOut;
        private System.Func<int, bool> _isBody, _isWisp;
        private readonly SmokeLight _light = new SmokeLight();
        private float _tint = 1f;
        private static Camera _camera;

        /// <summary>puff: the billows' sheet material (PuffMaterial). template: any material on the smoke shader, for
        /// the wisps' round soft texture (SmokeMaterial).</summary>
        public static ExhaleFx Create(Material puff, Material template = null)
        {
            if (puff == null)
            {
                return null;
            }

            var go = new GameObject("SmokerExhaleCloud");
            go.SetActive(false);
            var fx = go.AddComponent<ExhaleFx>();
            var cloud = new BreathCloud((uint)Random.Range(1, int.MaxValue));
            fx._cloud = cloud;
            fx._isWisp = cloud.IsWisp;
            fx._isBody = i => !cloud.IsWisp(i);
            fx._bodies = SmokeDraw.System(go.transform, "Billows", BreathCloud.Capacity, puff, false, 0f, 0.3f);
            // one of the sheet's shapes per billow, kept for its life (frame from the particle's random seed)
            var sheet = fx._bodies.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = CigaretteArt.PuffTiles;
            sheet.numTilesY = CigaretteArt.PuffTiles;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, CigaretteArt.PuffTiles * CigaretteArt.PuffTiles - 0.01f);
            sheet.cycleCount = 1;
            var wisp = CigaretteLook.SmokeMaterial(template ?? puff);
            fx._wisps = wisp != null ? SmokeDraw.System(go.transform, "Wisps", BreathCloud.Capacity, wisp, true, 0.06f, 0.2f) : null;
            go.SetActive(true);
            return fx;
        }

        /// <summary>A breath out from `mouth` (in `head`'s frame). strength below 1: a small mouth puff (the lighting
        /// draws), shorter, weaker, thinner. cigar: a mouthful let go, with its own sound.</summary>
        public void Breathe(Transform head, Vector3 mouth, float strength = 1f, bool cigar = false)
        {
            _head = head;
            _mouth = mouth;
            if (_cloud != null)
            {
                _cloud.Cold = ColdNow();
                _cloud.Breathe(strength);
            }
            if (cigar)
            {
                SmokeAudio.Play(SmokeSound.CigPuff, head, true, strength > 0.6f ? 1f : 0.75f, -1f, mouth);
            }
            else
            {
                SmokeAudio.Play(SmokeSound.Exhale, head, true, Mathf.Lerp(0.45f, 1f, strength), strength < 0.5f ? 0.3f : strength < 0.8f ? 0.65f : -1f, mouth);
            }

            if (head != null)
            {
                _tint = _light.Tint(head.TransformPoint(mouth));
                if (SmokerPlugin.DebugLog.Value)
                {
                    SmokerPlugin.Log.LogInfo($"Smoker: exhale {strength:0.00}, {_light.Describe()}");
                }
            }
        }

        /// <summary>The season's cold: winter (and its storms) a big cloud, late autumn / early spring between.</summary>
        private static float ColdNow()
        {
            try
            {
                switch (Seasons.Controller?.Status)
                {
                    case ESeasonStatus.Winter:
                    case ESeasonStatus.Storm:
                        return 1.6f;
                    case ESeasonStatus.AutumnLate:
                    case ESeasonStatus.SpringEarly:
                        return 1.25f;
                    default:
                        return 1f;
                }
            }
            catch
            {
                return 1f;
            }
        }

        /// <summary>Stops the breath going out (what is out drifts on): nobody breathes out while drawing in.</summary>
        public void Hush()
        {
            _cloud?.Hush();
            SmokeAudio.Fade(SmokeSound.Exhale, 0.08f);
            SmokeAudio.Fade(SmokeSound.CigPuff, 0.08f);
        }

        private void OnEnable() => Application.onBeforeRender += Frame;

        private void OnDisable() => Application.onBeforeRender -= Frame;

        private void Frame()
        {
            if (_cloud == null)
            {
                return;
            }

            try
            {
                Step();
            }
            catch (System.Exception ex)
            {
                // cosmetic: log once and stop rather than throw every frame
                SmokerPlugin.Log.LogWarning($"Smoker: exhale stopped: {ex.Message}");
                _cloud = null;
            }
        }

        private void Step()
        {
            var dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (_camera == null || !_camera.isActiveAndEnabled)
            {
                _camera = Camera.main;
            }

            if (_head == null)
            {
                _hasHead = false;
                _cloud.Hush();
                if (_cloud.Count == 0 && !_drawn)
                {
                    return;
                }
            }

            // nothing out, nothing coming and nothing left on screen: only the head is followed (the next breath needs its speed)
            var idle = !_drawn && _cloud.Count == 0 && !_cloud.Breathing;
            var mouth = V3.Zero;
            var forward = new V3(0f, 0f, 1f);
            var right = new V3(1f, 0f, 0f);
            if (_head != null)
            {
                var pos = _head.position;
                if (_hasHead)
                {
                    _headVelocity = Vector3.Lerp(_headVelocity, (pos - _lastHead) / dt, 0.5f);
                }

                _lastHead = pos;
                _hasHead = true;
                if (idle)
                {
                    return;
                }

                mouth = SmokeDraw.ToV3(_head.TransformPoint(_mouth + new Vector3(0f, 0f, 0.02f)));
                // out and a little down, as a breath leaves the lips; it rises back as it slows
                forward = SmokeDraw.ToV3(Quaternion.AngleAxis(10f, _head.right) * _head.forward);
                right = SmokeDraw.ToV3(_head.right);
                if (_cloud.Breathing)
                {
                    _tint = _light.Tint(_head.position);
                }
            }

            _cloud.Update(dt, mouth, forward, right, SmokeDraw.ToV3(_headVelocity));
            if (_camera != null)
            {
                _cloud.FadeNear(SmokeDraw.ToV3(_camera.transform.position));
            }

            var lit = SmokeDraw.BreathAlbedo * _tint;
            var alpha = _light.Alpha;
            SmokeDraw.Upload(_bodies, _cloud, ref _bodyOut, lit, alpha, _isBody);
            _drawn = _cloud.Count > 0;
            if (_wisps != null)
            {
                SmokeDraw.Upload(_wisps, _cloud, ref _wispOut, lit, alpha, _isWisp);
            }
        }
    }
}
