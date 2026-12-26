using SPTushonka.Reflection.Il2Cpp;
using System.Collections.Generic;
using System.Linq;
using EFT.CameraControl;
using UnityEngine;
using UnityEngine.Rendering;

namespace Smoker.Client
{
    /// <summary>The ash's and the coal's glow. Their surfaces are in the game's shader with the hands stencil (GameFinish),
    /// which is what keeps winter snow off (as on the paper and the pack); that shader can't glow, so the glow is drawn here,
    /// additive, from the parts' own emission maps and the _EmissionColor CigaretteBurn puts in their property blocks.
    /// Drawn by a command buffer on the game camera at AfterLighting, into the lit image like the game's own ambient passes
    /// there: after the depth of the opaque world (fingers, the weapon and walls hide it) and before TAA/DLSS (the surface under
    /// it gives the motion vectors). Every copy of a cigarette (armed, the lips preview, thrown) must be given to TrackCopy:
    /// its p0 surfaces can't glow, so an untracked copy shows no ember at all (2026-12-11: the armed copy was the missing
    /// ember; a screen capture then showed the glow arriving at every camera event tried, AfterForwardOpaque included).
    /// Soft particles are switched off for these draws only: on a mesh lying on its own surface they fade the glow to nothing.
    /// The meshes carry white vertex colours: the shader multiplies by them. The glow's mesh is the part's own, 2% larger about
    /// its centre, so it lies just in front of the surface; the surface has no Offset (p0's _Factor/_Units pull forward for
    /// positive values on this reversed-Z device).
    /// Failed 2026-12-11 (don't retry): the forward queue (no motion vectors: static at the tip); a stencil stamp under or
    /// after Standard and writing the game's _DisableSnowMask (snow stayed: how Hidden/Snowy spares the hands isn't that);
    /// an additive second material on the part (soft particles: no ember).</summary>
    internal static class TipGlow
    {
        private sealed class Part
        {
            public Renderer Renderer;
            public Material Glow;
        }

        private static readonly List<Part> Parts = new List<Part>();
        private static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private static readonly int TintId = Shader.PropertyToID("_TintColor");
        private static readonly int MainTexSt = Shader.PropertyToID("_MainTex_ST");
        private static readonly Dictionary<Texture, Material> Glows = new Dictionary<Texture, Material>();
        private static readonly int InvFade = Shader.PropertyToID("_InvFade");
        private static Shader _additive;

        /// <summary>How far the glow is drawn in front of its own surface, toward the eye (m): enough depth for the soft particles' fade
        /// to leave it whole (InvFade), too little to show it through the fingers or the lips.</summary>
        private const float TowardEye = 0.0005f;
        private static bool _hooked, _searched, _logged, _drew;
        private static CommandBuffer _buffer;
        private static Camera.CameraCallback _preCull;      // the exact delegate added (IL2CPP: combined and removed by hand)
        private static bool _failed;
        private static Camera _camera;

        /// <summary>Where in the game camera's frame the glow is drawn (into the lit image, before TAA/DLSS).</summary>
        private const CameraEvent At = CameraEvent.AfterLighting;

        /// <summary>Whether glows can be drawn (the additive shader is there): the caller keeps Standard otherwise.</summary>
        public static bool Available
        {
            get
            {
                if (!_searched)
                {
                    _searched = true;
                    var s = Shader.Find("Legacy Shaders/Particles/Additive");
                    _additive = s != null && s.isSupported ? s : null;
                    SmokerPlugin.Logger.LogInfo(_additive != null
                        ? "Smoker: the ash and coal glow drawn separately (snow-proof surfaces)"
                        : "Smoker: no additive shader: the ash and coal stay Standard (winter snow can lie on them)");
                }

                return _additive != null && PropKit.Particles != null;
            }
        }

        /// <summary>Glow this part with its Standard material's emission map (a part already tracked is left as it is).</summary>
        public static void Track(Renderer r, Material standard)
        {
            if (r == null || standard == null || !standard.HasProperty("_EmissionMap") || !Available)
            {
                return;
            }

            Prune();
            if (Parts.Exists(p => p.Renderer == r))
            {
                return;
            }

            var map = standard.GetTexture("_EmissionMap");
            if (map == null)
            {
                return;
            }

            Parts.Add(new Part { Renderer = r, Glow = (new Material(Glow(map)) { name = standard.name + "_glow" }).KeepLoaded() });
            Hook();
        }

        /// <summary>A copy of a cigarette (armed, the lips preview, thrown): its ash and coal glow too. Only the source's own parts are
        /// matched (every cigarette's are named Ash and Ember), and a part already tracked isn't added twice (it would glow double).</summary>
        public static void TrackCopy(Transform source, Transform copy)
        {
            if (source == null || copy == null)
            {
                return;
            }

            Prune();
            foreach (var p in Parts.ToArray())
            {
                if (p.Renderer.transform.parent != source)
                {
                    continue;
                }

                var mine = copy.Find(p.Renderer.name)?.GetComponent<Renderer>();
                if (mine != null && mine != p.Renderer && !Parts.Exists(q => q.Renderer == mine))
                {
                    Parts.Add(new Part { Renderer = mine, Glow = (new Material(p.Glow)).KeepLoaded() });
                }
            }
        }

        /// <summary>The parts whose cigarette is gone, their materials with them.</summary>
        private static void Prune()
        {
            for (var i = Parts.Count - 1; i >= 0; i--)
            {
                if (Parts[i].Renderer != null)
                {
                    continue;
                }

                if (Parts[i].Glow != null)
                {
                    Object.Destroy(Parts[i].Glow);
                }

                Parts.RemoveAt(i);
            }
        }

        private static Material Glow(Texture map)
        {
            if (!Glows.TryGetValue(map, out var m) || m == null)
            {
                m = (new Material(PropKit.Particles) { name = "smoker_tip_glow", shader = _additive, mainTexture = map }).KeepLoaded();
                // Soft particles fade a mesh lying on its own surface to nothing. The keyword is switched off round these draws, but only
                // when it reads on at PreCull; the game may switch it later in the frame. With the fade this short the glow, TowardEye in
                // front of its surface, is whole whatever the keyword says.
                if (m.HasProperty(InvFade))
                {
                    m.SetFloat(InvFade, 1e6f);
                }
                else
                {
                    SmokerPlugin.Logger.LogInfo("Smoker: the glow's shader has no _InvFade: soft particles can still fade it");
                }

                Object.DontDestroyOnLoad(m);
                Glows[map] = m;
            }

            return m;
        }

        private static void Hook()
        {
            if (!_hooked)
            {
                _preCull ??= (Camera.CameraCallback)(System.Action<Camera>)SafePreCull;
                Camera.onPreCull = Il2CppSystem.Delegate.Combine(Camera.onPreCull, _preCull)?.Cast<Camera.CameraCallback>();
                _hooked = true;
            }
        }

        /// <summary>Native code calls this: nothing may escape it (the glow stops instead, logged once).</summary>
        private static void SafePreCull(Camera cam)
        {
            if (_failed)
            {
                return;
            }

            try
            {
                PreCull(cam);
            }
            catch (System.Exception ex)
            {
                _failed = true;
                _buffer?.Clear();
                SmokerPlugin.Logger.LogWarning($"Smoker: the tip glow stopped: {ex.Message}");
            }
        }

        private static void PreCull(Camera cam)
        {
            if (Parts.Count == 0 && !_drew)
            {
                return;                 // nothing glows (nearly always): nothing to do for any camera
            }

            if (cam == null || cam != CameraManager.Instance.Camera)
            {
                return;
            }

            if (_camera != cam)
            {
                Detach();
                _buffer = _buffer ?? new CommandBuffer { name = "Smoker tip glow" };
                cam.AddCommandBuffer(At, _buffer);
                _camera = cam;
            }

            _buffer.Clear();
            var eye = cam.transform.position;
            var soft = Shader.IsKeywordEnabled("SOFTPARTICLES_ON");
            var any = false;
            for (var i = Parts.Count - 1; i >= 0; i--)
            {
                var p = Parts[i];
                if (p.Renderer == null)
                {
                    if (p.Glow != null)
                    {
                        Object.Destroy(p.Glow);
                    }

                    Parts.RemoveAt(i);
                    continue;
                }

                var r = p.Renderer;
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                {
                    continue;
                }

                // (SPT 5: Renderer.HasPropertyBlock has no native function in this game build; a renderer without a block reads back
                // black, which the emission test below skips)
                r.GetPropertyBlock(Block);
                var e = Block.GetColor(EmissionId);
                if (e.maxColorComponent <= 0.001f)
                {
                    continue;
                }

                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null)
                {
                    continue;
                }

                var c = UMath.Center(mesh.bounds);
                var world = r.localToWorldMatrix;
                // in front of its own surface by a set depth: what the soft particles' fade measures (InvFade), and more than the 2% gives
                var toEye = UMath.Mul(UMath.Normalized(UMath.Sub(eye, UMath.MultiplyPoint3x4(world, c))), TowardEye);
                var m = Matrix4x4.Translate(toEye) * world * Matrix4x4.Translate(c) * Matrix4x4.Scale(UMath.Mul(UMath.Vector3One, 1.02f)) * Matrix4x4.Translate(UMath.Neg(c));
                // the additive shader doubles colour and tint; alpha 0.5 keeps the map's alpha (1) whole
                p.Glow.SetColor(TintId, new Color { r = e.r * 0.5f, g = e.g * 0.5f, b = e.b * 0.5f, a = 0.5f });
                var st = Block.GetVector(MainTexSt);
                if (st.x != 0f || st.y != 0f)
                {
                    p.Glow.SetVector(MainTexSt, st);
                }

                if (!any && soft)
                {
                    _buffer.DisableShaderKeyword("SOFTPARTICLES_ON");
                }

                any = true;
                _buffer.DrawMesh(mesh, m, p.Glow, 0, 0);
            }

            _drew = any;
            if (any && soft)
            {
                _buffer.EnableShaderKeyword("SOFTPARTICLES_ON");
            }

            if (any && !_logged)
            {
                _logged = true;
                SmokerPlugin.Logger.LogInfo($"Smoker: tip glow drawing at {At} on {cam.name}, {cam.actualRenderingPath}, HDR {cam.allowHDR} (soft particles {(soft ? "on, off for it" : "off")}, MBOIT keywords: " +
                    $"{string.Join(" ", new[] { "MBOIT_PARTICLES_ON", "MBOIT_PARTICLES_OFF", "MBOIT_PARTICLES_MOMENTS", "MBOIT_PARTICLES_NORM", "MBOIT_PARTICLES_OUT" }.Where(Shader.IsKeywordEnabled))})");
            }
        }

        private static void Detach()
        {
            if (_camera != null && _buffer != null)
            {
                _camera.RemoveCommandBuffer(At, _buffer);
            }

            _camera = null;
        }

        /// <summary>Plugin teardown.</summary>
        public static void Unhook()
        {
            if (_hooked)
            {
                Camera.onPreCull = Il2CppSystem.Delegate.Remove(Camera.onPreCull, _preCull)?.Cast<Camera.CameraCallback>();
                _hooked = false;
            }

            Detach();
            _buffer?.Release();
            _buffer = null;
            Parts.Clear();
        }
    }
}
