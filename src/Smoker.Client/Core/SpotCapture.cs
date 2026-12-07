using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Smoker.Client
{
    /// <summary>TEMPORARY (2026-12-03), for the black spots: one key, one series of screenshots of the same pose, each with exactly one
    /// thing changed and put back, and a text file of what is drawn and lit there. The first and last are unchanged: if they differ, the
    /// pose moved and the series doesn't count. Off unless the key is set; nothing is kept changed.</summary>
    internal static class SpotCapture
    {
        private static bool _running;

        public static void Run(MonoBehaviour on)
        {
            if (!_running)
            {
                _running = true;
                on.StartCoroutine(Guard(Series(null)));
            }
        }

        /// <summary>The flame at the cigarette (2026-12-05, Joel: "the flame is visible during the approach, but disappears when the lighter is
        /// held up to the cigarette"): the same series at the moment the tip first meets a drawing flame, time held still, with the
        /// cigarette, the lighter (not its flame) and the hands each hidden in turn, and the flame alone; into BepInEx/SmokerFlameCapture.</summary>
        public static void RunFlame(MonoBehaviour on, string clip, Transform cig, Transform lighter, Transform ribbon, float near, float pull)
        {
            if (!_running)
            {
                _running = true;
                on.StartCoroutine(Guard(Series(new FlameShot { Clip = clip, Cig = cig, Lighter = lighter, Ribbon = ribbon, Near = near, Pull = pull })));
            }
        }

        private sealed class FlameShot
        {
            public string Clip;
            public Transform Cig, Lighter, Ribbon;
            public float Near, Pull;
        }

        private static bool IsFlame(Renderer r, FlameShot f) =>
            f.Ribbon != null && (r.transform == f.Ribbon || r.transform.IsChildOf(f.Ribbon)) || r.name.IndexOf("Flame", StringComparison.OrdinalIgnoreCase) >= 0;

        private static IEnumerator Guard(IEnumerator series)
        {
            while (true)
            {
                try
                {
                    if (!series.MoveNext())
                    {
                        break;
                    }
                }
                catch (Exception ex)
                {
                    SmokerPlugin.Logger.LogWarning($"Smoker: black spot capture stopped: {ex.Message}");
                    break;
                }

                yield return series.Current;
            }

            (series as IDisposable)?.Dispose();
            _running = false;
        }

        private static IEnumerator Series(FlameShot flame)
        {
            var cam = Camera.main;
            if (cam == null)
            {
                yield break;
            }

            var dir = Path.Combine(BepInEx.Paths.BepInExRootPath, flame != null ? "SmokerFlameCapture" : "SmokerBlackSpots",
                DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + (flame != null ? "_" + Clean(flame.Clip) : ""));
            Directory.CreateDirectory(dir);
            var eye = cam.transform.position;
            var near = UnityEngine.Object.FindObjectsOfType<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy &&
                !(r?.TryCast<ParticleSystemRenderer>() != null) && r.bounds.SqrDistance(eye) < 0.9f * 0.9f && UMath.Magnitude(UMath.Size(r.bounds)) < 4f).ToArray();
            var lights = UnityEngine.Object.FindObjectsOfType<Light>().Where(l => l.isActiveAndEnabled && l.intensity > 0f &&
                (l.type == LightType.Directional || UMath.Distance(l.transform.position, eye) < l.range + 1f)).ToArray();
            File.WriteAllText(Path.Combine(dir, "report.txt"), (flame != null ? FlameReport(cam, flame, near) : "") + Report(cam, near, lights));

            // ours: the smoking props; hands: the skinned meshes about the eye
            var ours = near.Where(r => r.sharedMaterials.Any(m => m != null && m.name.StartsWith("smoker_", StringComparison.Ordinal))).ToArray();
            var hands = near.OfType<SkinnedMeshRenderer>().ToArray();
            var steps = new List<(string Name, Func<Action> Change)>
            {
                ("00_unchanged", () => null),
                ("01_props_receive_no_shadows", () => Each(ours, r => r.receiveShadows, (r, v) => r.receiveShadows = v, false)),
                ("02_props_no_light_probes", () => Each(ours, r => r.lightProbeUsage, (r, v) => r.lightProbeUsage = v, LightProbeUsage.Off)),
                ("03_props_no_reflections", () => Each(ours, r => r.reflectionProbeUsage, (r, v) => r.reflectionProbeUsage = v, ReflectionProbeUsage.Off)),
                ("04_props_no_property_blocks", () => Blocks(ours)),
                ("05_hands_cast_no_shadows", () => Each(hands, r => r.shadowCastingMode, (r, v) => r.shadowCastingMode = v, ShadowCastingMode.Off)),
                ("06_hands_receive_no_shadows", () => Each(hands, r => r.receiveShadows, (r, v) => r.receiveShadows = v, false)),
                ("07_hands_hidden", () => Each(hands.Where(r => r.shadowCastingMode != ShadowCastingMode.ShadowsOnly).ToArray(), r => r.enabled, (r, v) => r.enabled = v, false)),
                ("08_shadow_only_bodies_hidden", () => Each(near.Where(r => r.shadowCastingMode == ShadowCastingMode.ShadowsOnly).ToArray(), r => r.enabled, (r, v) => r.enabled = v, false)),
                ("09_no_light_casts_shadows", () => Each(lights, l => l.shadows, (l, v) => l.shadows = v, LightShadows.None)),
                ("10_flame_lights_off", () => Each(lights.Where(l => l.name.StartsWith("Flame", StringComparison.Ordinal)).ToArray(), l => l.enabled, (l, v) => l.enabled = v, false)),
            };
            if (flame != null)
            {
                Renderer[] Under(Transform t) => t == null ? new Renderer[0]
                    : t.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && !IsFlame(r, flame)).ToArray();
                steps.InsertRange(1, new List<(string, Func<Action>)>
                {
                    ("F1_cigarette_hidden", () => Each(Under(flame.Cig), r => r.enabled, (r, v) => r.enabled = v, false)),
                    ("F2_lighter_hidden_flame_kept", () => Each(Under(flame.Lighter), r => r.enabled, (r, v) => r.enabled = v, false)),
                    ("F3_hands_hidden", () => Each(hands.Where(r => r.shadowCastingMode != ShadowCastingMode.ShadowsOnly).ToArray(), r => r.enabled, (r, v) => r.enabled = v, false)),
                    ("F4_flame_alone", () => Each(near.Where(r => !IsFlame(r, flame)).ToArray(), r => r.enabled, (r, v) => r.enabled = v, false)),
                });
            }

            for (var i = 0; i < UMath.Min(lights.Length, 8); i++)
            {
                var light = lights[i];
                steps.Add(($"{11 + i:00}_without_light_{Clean(light.name)}", () => Each(new[] { light }, l => l.enabled, (l, v) => l.enabled = v, false)));
            }

            // the camera's own effects, one at a time (ambient occlusion is one suspect among the others)
            foreach (var effect in cam.GetComponents<MonoBehaviour>().Where(b => b != null && b.enabled && Draws(b)).Take(24))
            {
                var e = effect;
                steps.Add(($"30_without_effect_{Clean(e.GetType().Name)}", () => Each(new[] { e }, b => b.enabled, (b, v) => b.enabled = v, false)));
            }

            steps.Add(("99_unchanged_again", () => null));
            Action undo = null;
            var scale = Time.timeScale;
            if (flame != null)
            {
                Time.timeScale = 0f;              // the pose and the flame held still for the whole series
            }

            try
            {
                foreach (var (name, change) in steps)
                {
                    undo = change();
                    // three frames: shadow maps and anything kept from the frame before have caught up
                    yield return null;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
                    yield return null;
                    yield return null;
                    undo?.Invoke();
                    undo = null;
                }
            }
            finally
            {
                undo?.Invoke();
                if (flame != null)
                {
                    Time.timeScale = scale;
                }
            }

            SmokerPlugin.Logger.LogInfo($"Smoker: {(flame != null ? "flame" : "black spot")} capture done: {steps.Count} pictures and report.txt in {dir}");
        }

        private static Action Each<T, V>(T[] on, Func<T, V> get, Action<T, V> set, V value) where T : UnityEngine.Object
        {
            var old = on.Select(get).ToArray();
            foreach (var o in on)
            {
                set(o, value);
            }

            return () =>
            {
                for (var i = 0; i < on.Length; i++)
                {
                    if (on[i] != null)
                    {
                        set(on[i], old[i]);
                    }
                }
            };
        }

        private static Action Blocks(Renderer[] on)
        {
            var old = on.Select(r =>
            {
                var whole = new MaterialPropertyBlock();
                r.GetPropertyBlock(whole);
                return (whole, parts: Enumerable.Range(0, r.sharedMaterials.Length).Select(i =>
                {
                    var b = new MaterialPropertyBlock();
                    r.GetPropertyBlock(b, i);
                    return b;
                }).ToArray());
            }).ToArray();
            foreach (var r in on)
            {
                r.SetPropertyBlock(null);
                for (var i = 0; i < r.sharedMaterials.Length; i++)
                {
                    r.SetPropertyBlock(null, i);
                }
            }

            return () =>
            {
                for (var k = 0; k < on.Length; k++)
                {
                    if (on[k] == null)
                    {
                        continue;
                    }

                    on[k].SetPropertyBlock(old[k].whole.isEmpty ? null : old[k].whole);
                    for (var i = 0; i < old[k].parts.Length; i++)
                    {
                        on[k].SetPropertyBlock(old[k].parts[i].isEmpty ? null : old[k].parts[i], i);
                    }
                }
            };
        }

        /// <summary>Has a hand in the picture: draws into it or adds to the camera's commands.</summary>
        private static bool Draws(MonoBehaviour b)
        {
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            return new[] { "OnRenderImage", "OnPreRender", "OnPreCull", "OnPostRender" }.Any(m => b.GetType().GetMethod(m, any, null, m == "OnRenderImage" ? new[] { typeof(RenderTexture), typeof(RenderTexture) } : Type.EmptyTypes, null) != null);
        }

        private static string FlameReport(Camera cam, FlameShot f, Renderer[] near)
        {
            var s = new StringBuilder();
            s.AppendLine($"FLAME CAPTURE: clip {f.Clip}; tip in the flame {f.Near:0.00}, draw pull {f.Pull:0.00}");
            var ribbon = f.Ribbon != null ? f.Ribbon.GetComponent<Renderer>() : null;
            if (ribbon != null)
            {
                var mat = ribbon.sharedMaterial;
                var c = UMath.Center(ribbon.bounds);
                var v = cam.WorldToViewportPoint(c);
                s.AppendLine($"  ribbon: enabled {ribbon.enabled}, visible {ribbon.isVisible}, layer {ribbon.gameObject.layer}, shader {(mat != null ? mat.shader.name : "none")}, " +
                             $"queue {(mat != null ? mat.renderQueue : -1)}, bounds {UMath.Mul(UMath.Size(ribbon.bounds), 100f)} cm, centre on screen ({v.x:0.000}, {v.y:0.000}) {v.z * 100f:0.0} cm from the eye");
                var mf = ribbon.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    var cols = mf.sharedMesh.colors;
                    s.AppendLine($"  ribbon vertex alpha: max {(cols.Length > 0 ? cols.Max(x => x.a) : 0f):0.00}, mean {(cols.Length > 0 ? cols.Average(x => x.a) : 0f):0.00}");
                }
            }

            if (f.Cig != null)
            {
                var tip = f.Cig.TransformPoint(new Vector3 { x = 0f, y = 0f, z = TrueLength.TipZ });
                var v = cam.WorldToViewportPoint(tip);
                s.AppendLine($"  cigarette tip on screen ({v.x:0.000}, {v.y:0.000}) {v.z * 100f:0.0} cm from the eye");
            }

            foreach (var r in near.Where(r => r?.TryCast<SkinnedMeshRenderer>() != null).Take(4))
            {
                var v = cam.WorldToViewportPoint(r.bounds.ClosestPoint(cam.transform.position));
                s.AppendLine($"  hands mesh {r.name}: nearest point {v.z * 100f:0.0} cm from the eye");
            }

            s.AppendLine();
            return s.ToString();
        }

        private static string Clean(string s) => new string(s.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());

        private static string Report(Camera cam, Renderer[] near, Light[] lights)
        {
            var s = new StringBuilder();
            var live = SmokeEvents.Live;
            s.AppendLine($"smoke: {(live != null ? $"{live.Tool}, golden {live.Golden}, armed {live.Armed}" : "armed or none")}; camera path {cam.actualRenderingPath}, FOV {cam.fieldOfView:0}; " +
                         $"quality shadows {QualitySettings.shadows} {QualitySettings.shadowResolution} distance {QualitySettings.shadowDistance:0}");
            s.AppendLine("camera components: " + string.Join(", ", cam.GetComponents<MonoBehaviour>().Where(b => b != null).Select(b => b.GetType().Name + (b.enabled ? "" : " (off)"))));
            foreach (var l in lights)
            {
                s.AppendLine($"light {l.name}: {l.type}, {l.intensity:0.00}, range {l.range:0.0}, {UMath.Distance(l.transform.position, cam.transform.position):0.00} m away, shadows {l.shadows} " +
                             $"strength {l.shadowStrength:0.00} bias {l.shadowBias:0.000} normal {l.shadowNormalBias:0.00} near {l.shadowNearPlane:0.00}, mask {l.cullingMask:X8}, mode {l.renderMode}");
            }

            foreach (var r in near.OrderBy(r => r.bounds.SqrDistance(cam.transform.position)))
            {
                var mesh = r?.TryCast<SkinnedMeshRenderer>() is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                var scale = r.transform.lossyScale;
                s.AppendLine($"{(r?.TryCast<SkinnedMeshRenderer>() != null ? "skinned" : "mesh")} {r.transform.parent?.name}/{r.name}: layer {r.gameObject.layer}, cast {r.shadowCastingMode}, receive {r.receiveShadows}, " +
                             $"probes {r.lightProbeUsage}/{r.reflectionProbeUsage}, scale {scale:F3}{(scale.x * scale.y * scale.z < 0f ? " NEGATIVE" : "")}, block {r.HasPropertyBlock()}, " +
                             $"{(mesh == null ? "no mesh" : $"mesh {mesh.name}, {mesh.vertexCount} verts, normals {mesh.HasVertexAttribute(VertexAttribute.Normal)}, tangents {mesh.HasVertexAttribute(VertexAttribute.Tangent)}")}");
                foreach (var m in r.sharedMaterials.Where(m => m != null))
                {
                    var values = new[] { "_Color", "_SpecColor", "_ReflectColor" }.Where(m.HasProperty).Select(p => $"{p} {m.GetColor(p)}")
                        .Concat(new[] { "_MainTex", "_BumpMap", "_SpecMap" }.Where(m.HasProperty).Select(p => $"{p} {(m.GetTexture(p) != null ? m.GetTexture(p).name : "none")}"));
                    s.AppendLine($"    {m.name}: {m.shader?.name}, queue {m.renderQueue}, {string.Join(", ", values)}; keywords {string.Join(" ", m.shaderKeywords)}");
                }
            }

            // two renderers drawing the same mesh in the same place fight for every pixel
            foreach (var g in near.Where(r => r.shadowCastingMode != ShadowCastingMode.ShadowsOnly).GroupBy(r => (r?.TryCast<SkinnedMeshRenderer>() is SkinnedMeshRenderer sk ? sk.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh, Round(UMath.Center(r.bounds)))).Where(g => g.Key.Item1 != null && g.Count() > 1))
            {
                s.AppendLine($"DRAWN TWICE: {g.Key.Item1.name} by {string.Join(" and ", g.Select(r => r.transform.parent?.name + "/" + r.name))}");
            }

            return s.ToString();
        }

        private static Vector3Int Round(Vector3 v) => Vector3Int.RoundToInt(UMath.Mul(v, 500f));
    }
}
