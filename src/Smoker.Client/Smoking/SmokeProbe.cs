using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EFT;
using UnityEngine;

namespace Smoker.Client
{
    /// <summary>F12 "Animation diagnostics": where everything really is, twice in a smoke (in the light-up and in the
    /// smoking), measured after the frame is drawn so the IK and the view squash have been applied. One log section each
    /// for the props against the hands, the light-up's flame against the tip, what is on screen, and the rig (layers,
    /// squash, IK weights). Read-only: it never moves anything.</summary>
    internal sealed class SmokeProbe
    {
        private static readonly float[] Moments = { 1.5f, 6.5f };

        private readonly SmokeEvents _smoke;
        private readonly Player _player;
        private readonly Transform _cigarette, _lighter, _rightMarker, _leftMarker;
        private readonly Func<bool> _flameDrawn;

        public SmokeProbe(SmokeEvents smoke, Player player, Transform cigarette, Transform lighter, Transform rightMarker, Transform leftMarker,
            Func<bool> flameDrawn)
        {
            _smoke = smoke;
            _player = player;
            _cigarette = cigarette;
            _lighter = lighter;
            _rightMarker = rightMarker;
            _leftMarker = leftMarker;
            _flameDrawn = flameDrawn;
        }

        public IEnumerator Run()
        {
            var started = Time.time;
            foreach (var at in Moments)
            {
                while (Time.time - started < at)
                {
                    yield return null;
                }

                yield return new WaitForEndOfFrame();
                try
                {
                    foreach (var line in Report(at))
                    {
                        SmokerPlugin.Logger.LogInfo("Smoker: " + line);
                    }
                }
                catch (Exception ex)
                {
                    SmokerPlugin.Logger.LogWarning($"Smoker: diagnostics stopped: {ex.Message}");
                    yield break;
                }
            }
        }

        private Transform RightPalm => _player.PlayerBones != null ? _player.PlayerBones.RightPalm : null;
        private Transform LeftPalm => _player.PlayerBones != null ? _player.PlayerBones.LeftPalm : null;

        private IEnumerable<string> Report(float at)
        {
            yield return $"{at:0.0}s into the smoke: {Props()}";
            var view = UnityEngine.Camera.main;
            if (view != null)
            {
                yield return "  " + ViewAxis(view);
                if (_smoke.Flame != null && _cigarette != null)
                {
                    yield return "  " + LightUp(view);
                    yield return "  " + FlameRibbon(view);
                }

                yield return "  " + OnScreen(view);
            }

            var animator = _smoke.GetComponent<Animator>();
            if (animator != null && _cigarette != null && _lighter != null && _rightMarker != null && _leftMarker != null)
            {
                yield return "  " + Placement(animator);
                yield return "  " + Squash();
                yield return "  " + Layers(animator);
            }
        }

        private static string Cm(Transform a, Transform b) => a != null && b != null ? $"{UMath.Distance(a.position, b.position) * 100f:0.0}cm" : "n/a";

        private static string Shown(Transform t) => t != null && t.gameObject.activeInHierarchy ? "shown" : "hidden";

        private string Props() =>
            $"cigarette {Shown(_cigarette)} {Cm(_cigarette, RightPalm)} from the right hand, lighter {Shown(_lighter)} {Cm(_lighter, LeftPalm)} " +
            $"from the left hand; IK markers off the hands: right {Cm(_rightMarker, RightPalm)}, left {Cm(_leftMarker, LeftPalm)}";

        private string ViewAxis(Camera view) =>
            $"camera transform +Z is {(_smoke.Head != null ? Vector3.Angle(_smoke.Head.forward, view.transform.forward) : -1f):0.0}deg off the view direction";

        private Vector3 Tip => _cigarette.TransformPoint(new Vector3 { x = 0f, y = 0f, z = PropLayout.TipZ });

        private string LightUp(Camera view)
        {
            var flame = _smoke.Flame;
            var top = flame.TransformPoint(new Vector3 { x = 0f, y = 0f, z = 0.019f });
            var tipView = view.WorldToViewportPoint(Tip);
            return $"light-up: flame {(flame.gameObject.activeInHierarchy ? "on" : "off")}, flame root {UMath.Distance(flame.position, Tip) * 100f:0.0}cm " +
                   $"and flame top {UMath.Distance(top, Tip) * 100f:0.0}cm from the tip; tip on screen ({tipView.x:0.00}, {tipView.y:0.00}); flame " +
                   $"{Vector3.Angle(flame.forward, _smoke.transform.TransformVector(SmokeEvents.BodyUp)):0}deg off body-up";
        }

        /// <summary>The ribbon FlameFx draws (2026-11-24: the light showed and the flame never did).</summary>
        private string FlameRibbon(Camera view)
        {
            var flame = _smoke.Flame;
            var ribbon = (_smoke.Lighter != null ? _smoke.Lighter.Find("SmokerFlameFx/FlameRibbon") : null) ?? flame.Find("FlameRibbon");
            var renderer = ribbon != null ? ribbon.GetComponent<MeshRenderer>() : null;
            var mesh = ribbon != null ? ribbon.GetComponent<MeshFilter>()?.sharedMesh : null;
            if (renderer == null || mesh == null)
            {
                var under = flame.GetComponentsInChildren<Renderer>(true).Select(r => $"{r.name} {(r.enabled ? "on" : "off")}");
                return $"flame ribbon: none (FlameFx {(_flameDrawn() ? "attached" : "not attached")}); flame lossy scale {flame.lossyScale}; " +
                       $"renderers under the flame: {string.Join(", ", under)}";
            }

            var alpha = mesh.colors.Length > 0 ? mesh.colors.Max(c => c.a) : -1f;
            var bounds = renderer.bounds;
            var centre = view.WorldToViewportPoint(UMath.Center(bounds));
            var material = renderer.sharedMaterial;
            var drawnWith = material != null
                ? $"{material.name} / {material.shader.name} queue {material.renderQueue} tex {(material.mainTexture != null ? material.mainTexture.name : "none")}"
                : "none";
            return $"flame ribbon: renderer {(renderer.enabled ? "on" : "off")}, object {(ribbon.gameObject.activeInHierarchy ? "active" : "inactive")}, " +
                   $"visible {renderer.isVisible}, layer {ribbon.gameObject.layer} (camera mask has it: {(view.cullingMask & (1 << ribbon.gameObject.layer)) != 0}); " +
                   $"{mesh.vertexCount} verts, bounds {UMath.Size(bounds).x * 100f:0.00}x{UMath.Size(bounds).y * 100f:0.00}x{UMath.Size(bounds).z * 100f:0.00}cm, centre " +
                   $"{UMath.Distance(UMath.Center(bounds), Tip) * 100f:0.0}cm from the tip on screen ({centre.x:0.00}, {centre.y:0.00}, {centre.z:0.00}); " +
                   $"max vertex alpha {alpha:0.00}; flame lossy scale {flame.lossyScale}; material {drawnWith}";
        }

        private string OnScreen(Camera view)
        {
            string At(Transform t)
            {
                if (t == null)
                {
                    return "n/a";
                }

                var p = view.WorldToViewportPoint(t.position);
                return $"({p.x:0.00}, {p.y:0.00}, {p.z:0.00})";
            }

            var head = _smoke.Head;
            return $"on screen: cigarette {At(_cigarette)}, lighter {At(_lighter)}, right hand {At(RightPalm)}, left hand {At(LeftPalm)}; " +
                   $"FOV {view.fieldOfView:0}, camera {(head != null ? UMath.Mul(head.InverseTransformPoint(view.transform.position), 100f) : UMath.Vector3Zero):F1}cm from Cam";
        }

        private string Placement(Animator animator)
        {
            float Off(Transform hand, Transform marker) => hand != null ? Quaternion.Angle(hand.rotation, marker.rotation) : 0f;
            var scale = animator.transform.lossyScale;
            return $"real-hand placement moved the cigarette {Cm(_cigarette, _cigarette.parent)} and the lighter {Cm(_lighter, _lighter.parent)}; " +
                   $"hands turned off their markers: right {Off(RightPalm, _rightMarker):0.0}deg, left {Off(LeftPalm, _leftMarker):0.0}deg; " +
                   $"view squash {scale.z / UMath.Max(0.0001f, scale.x):0.00}";
        }

        /// <summary>The game squashes the ribcage and the hands prefab along their own local Z by RibcageScaleCurrent (1 at FOV
        /// 50 .. 0.65 at FOV 75, FirstPersonStrategy). Props live under the hands prefab, the real palms under the ribcage:
        /// both squash axes, and the IK weights.</summary>
        private string Squash()
        {
            var ribcage = _player.PlayerBones.Ribcage != null ? _player.PlayerBones.Ribcage.Original : null;
            var hands = _player.HandsController != null && _player.HandsController.HandsHierarchy != null ? _player.HandsController.HandsHierarchy.Self : null;
            string Scale(Transform t) => t != null ? t.localScale.ToString("F3") : "n/a";
            return $"squash {_player.RibcageScaleCurrent:0.000}; ribcage scale {Scale(ribcage)}, hands prefab scale {Scale(hands)}, squash axes " +
                   $"{(ribcage != null && hands != null ? Vector3.Angle(ribcage.forward, hands.forward) : -1f):0.0}deg apart; " +
                   $"IK weight right {SmokeEvents.RightHandIk(_player):0.00} left {SmokeEvents.LeftHandIk(_player):0.00}; palm lossy scale right " +
                   $"{(RightPalm != null ? RightPalm.lossyScale.ToString("F3") : "n/a")}, cigarette lossy scale {_cigarette.lossyScale:F3}";
        }

        private string Layers(Animator animator)
        {
            var hands = HandsLayers.Of(animator);
            var layers = Enumerable.Range(0, animator.layerCount).Select(i => $"{animator.GetLayerName(i)} {animator.GetLayerWeight(i):0.00}");
            var clips = animator.GetCurrentAnimatorClipInfo(hands);
            return $"layers {string.Join(", ", layers)}; hands layer playing {(clips.Length > 0 ? clips[0].clip.name : "nothing")} at " +
                   $"{animator.GetCurrentAnimatorStateInfo(hands).normalizedTime:0.00}{(animator.IsInTransition(hands) ? " (blending)" : "")}; " +
                   $"lighter in the left marker's frame {UMath.Mul(_leftMarker.InverseTransformPoint(_lighter.position), 100f):F1}cm (grip: (-10.5, -4.0, 3.5)), " +
                   $"cigarette in the right marker's frame {UMath.Mul(_rightMarker.InverseTransformPoint(_cigarette.position), 100f):F1}cm";
        }
    }
}
