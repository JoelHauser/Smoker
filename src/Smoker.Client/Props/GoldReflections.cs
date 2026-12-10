using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Smoker.Client
{
    /// <summary>The golden cigarette's reflections: a small realtime reflection probe that follows the cigarette and
    /// re-captures what is really around it (the room, the sky, lamps, muzzle flashes) a few times a second while a
    /// golden cigarette is out, so its metal reflects the place it is smoked in. EFT's maps may have no probe near the
    /// hands (a metal Standard surface with no probe only reflects the ambient sky and reads flat). Only for golden
    /// cigarettes (1 in 100): one 128 px probe, its six faces time-sliced over frames, the hands' own layer left out.</summary>
    internal sealed class GoldReflections
    {
        private const float Every = 0.35f;
        private GameObject _go;
        private ReflectionProbe _probe;
        private float _nextAt;
        private int _render = -1;
        private bool _logged;

        public void Begin()
        {
            if (_go == null)
            {
                _go = new GameObject("SmokerGoldReflections");
                Object.DontDestroyOnLoad(_go);
                _probe = _go.AddComponent<ReflectionProbe>();
                _probe.mode = ReflectionProbeMode.Realtime;
                _probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                _probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
                EngineSafe.Set("ReflectionProbe.resolution", () => _probe.resolution = 128);
                EngineSafe.Set("ReflectionProbe.hdr", () => _probe.hdr = true);
                _probe.size = new Vector3 { x = 0.6f, y = 0.6f, z = 0.6f };     // only the cigarette sits inside it
                EngineSafe.Set("ReflectionProbe.boxProjection", () => _probe.boxProjection = false);
                EngineSafe.Set("ReflectionProbe.importance", () => _probe.importance = 1000);                         // over any map probe nearby
                EngineSafe.Set("ReflectionProbe.blendDistance", () => _probe.blendDistance = 0.05f);
                EngineSafe.Set("ReflectionProbe.nearClipPlane", () => _probe.nearClipPlane = 0.06f);
                EngineSafe.Set("ReflectionProbe.farClipPlane", () => _probe.farClipPlane = 80f);
                _probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            }

            _go.SetActive(true);
            _nextAt = 0f;
            _render = -1;
            _logged = false;
        }

        /// <summary>Each frame while the golden cigarette is out: follow it, re-capture every Every seconds.</summary>
        public void Tick(Transform cigarette)
        {
            if (_go == null || !_go.activeSelf || cigarette == null)
            {
                return;
            }

            _go.transform.position = cigarette.position;
            if (Time.time >= _nextAt && (_render < 0 || _probe.IsFinishedRendering(_render)))
            {
                var cam = Camera.main;
                // the hands and the cigarette are on one layer in first person: leave it out, or the probe sees the
                // inside of the hand holding it
                _probe.cullingMask = (cam != null ? cam.cullingMask : ~0) & ~(1 << cigarette.gameObject.layer);
                _render = _probe.RenderProbe();
                _nextAt = Time.time + Every;
            }

            if (!_logged && _render >= 0 && _probe.IsFinishedRendering(_render) && SmokerPlugin.DebugLog.Value)
            {
                _logged = true;
                var paper = cigarette.Find("Paper")?.GetComponent<Renderer>();
                // 1.3.5 strips Renderer.GetClosestReflectionProbes: the blend list is no longer readable
                SmokerPlugin.Logger.LogInfo($"Smoker: golden reflections: probe {_probe.name} rendered, " +
                                           $"reflection usage {paper?.reflectionProbeUsage}, light probes {paper?.lightProbeUsage}");
            }
        }

        public void End()
        {
            if (_go != null && _go.activeSelf)
            {
                _go.SetActive(false);
            }
        }

        public void Destroy()
        {
            if (_go != null)
            {
                Object.Destroy(_go);
                _go = null;
            }
        }
    }
}
