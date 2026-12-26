using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Smoker.Client
{
    /// <summary>The cigarette in the lips kept drawn (Joel 2026-12-06: after a weapon-up switch it could go unseen while its tip
    /// smoke went on). Four times a second the parts that make it a cigarette are checked: switched off, turned to shadow only,
    /// forced off, moved off the hands' layer, or left without a material by anyone. Each is put back and said once in the log,
    /// naming what was wrong, so the cause shows the next time it happens. Drawn and still unseen by every camera for half a
    /// second is logged once too, with where it is.</summary>
    internal sealed partial class ArmedSmoke
    {
        private static readonly string[] Guarded = { "Paper", "Filter", "FilterStain", "Band", "Head" };
        private readonly HashSet<string> _guardSaid = new HashSet<string>();
        private float _guardAt;
        private float _unseenSince = -1f;
        private bool _unseenSaid;

        private void GuardVisible()
        {
            if (_cig == null || _discarded)
            {
                return;
            }

            var now = Time.time;
            if (now < _guardAt)
            {
                return;
            }

            _guardAt = now + 0.25f;
            var layer = _palm != null && _palm.gameObject.layer != 0 ? _palm.gameObject.layer : -1;
            if (!_cig.gameObject.activeSelf)
            {
                _cig.gameObject.SetActive(true);
                Fixed("the cigarette's root was switched off");
            }

            Renderer paper = null;
            foreach (var name in Guarded)
            {
                var part = _cig.Find(name);
                var r = part != null ? part.GetComponent<Renderer>() : null;
                if (r == null)
                {
                    continue;
                }

                if (name == "Paper")
                {
                    paper = r;
                }

                if (!part.gameObject.activeSelf)
                {
                    part.gameObject.SetActive(true);
                    Fixed($"{name} switched off (inactive)");
                }

                if (!r.enabled)
                {
                    r.enabled = true;
                    Fixed($"{name} renderer disabled");
                }

                if (r.forceRenderingOff)
                {
                    r.forceRenderingOff = false;
                    Fixed($"{name} forced off (forceRenderingOff)");
                }

                if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    Fixed($"{name} drawn as shadow only");
                }

                if (layer >= 0 && part.gameObject.layer != layer)
                {
                    Fixed($"{name} on layer {part.gameObject.layer}, not the hands' {layer}");
                    part.gameObject.layer = layer;
                }

                if (r.sharedMaterial == null)
                {
                    var fallback = name == "Paper" ? CigaretteLook.PaperMaterial : null;
                    Fixed($"{name} has no material (destroyed){(fallback != null ? ": the plain paper instead" : "")}");
                    if (fallback != null)
                    {
                        r.sharedMaterial = fallback;
                    }
                }
            }

            // drawn, nothing wrong with it, and still seen by no camera: where it is, once a cigarette
            if (paper != null && paper.enabled && paper.gameObject.activeInHierarchy && !paper.isVisible && _phase == ArmedPhase.None)
            {
                if (_unseenSince < 0f)
                {
                    _unseenSince = now;
                }
                else if (!_unseenSaid && now - _unseenSince > 0.5f)
                {
                    _unseenSaid = true;
                    var cam = Camera.main;
                    var onScreen = cam != null ? cam.WorldToViewportPoint(UMath.Center(paper.bounds)) : UMath.Vector3Zero;
                    Note($"the cigarette in the lips is drawn but no camera has seen it for 0.5 s: at {Cm(_lipsPos)} from the camera, " +
                         $"on screen ({onScreen.x:0.00}, {onScreen.y:0.00}, {onScreen.z:0.00}), bounds {UMath.Mul(UMath.Size(paper.bounds), 100f):F1} cm, " +
                         $"main camera {(cam != null ? cam.name : "none")} mask has layer {paper.gameObject.layer}: " +
                         $"{(cam != null && (cam.cullingMask & (1 << paper.gameObject.layer)) != 0)}; {Look()}");
                }
            }
            else
            {
                _unseenSince = -1f;
            }
        }

        private void Fixed(string what)
        {
            if (_guardSaid.Add(what))
            {
                SmokerPlugin.Logger.LogWarning($"Smoker: armed: the cigarette in the lips was hidden: {what}; shown again ({Look()})");
            }
        }
    }
}
