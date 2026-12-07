using SPTushonka.Reflection.Il2Cpp;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Smoker.Client
{
    internal enum CigaretteShadingTest { Normal, NoShadowsOnIt, FlatNormals, NoProbes, NoShine, StandardShader, NoTint, OtherLayer }

    /// <summary>F12 Debug "Cigarette shading test": one suspect at a time taken off the cigarette being shown, live, so the same
    /// pose can be compared. Testing only; put back when set to Normal.</summary>
    internal static class CigaretteShading
    {
        private sealed class Kept
        {
            public Renderer Part;
            public Material Material, Own;
            public bool Shadows;
            public LightProbeUsage Light;
            public ReflectionProbeUsage Reflection;
            public int Layer;
            public MaterialPropertyBlock Block;
        }

        private static readonly List<Kept> Parts = new List<Kept>();
        private static Transform _on;
        private static CigaretteShadingTest _as;

        /// <summary>Every frame, before rendering, with the cigarette as it is drawn.</summary>
        public static void Tick(Transform cigarette, Material standard)
        {
            var want = SmokerPlugin.CigaretteShadingChoice.Value;
            if (cigarette == null || want == _as && Il2CppHelpers.Same(cigarette, _on))
            {
                return;
            }

            Restore();
            _on = cigarette;
            _as = want;
            if (want == CigaretteShadingTest.Normal)
            {
                return;
            }

            foreach (var name in new[] { "Paper", "Filter", "FilterStain", "Band", "Tobacco" })
            {
                var r = cigarette.Find(name)?.GetComponent<Renderer>();
                if (r == null || r.sharedMaterial == null)
                {
                    continue;
                }

                var k = new Kept { Part = r, Material = r.sharedMaterial, Shadows = r.receiveShadows, Light = r.lightProbeUsage, Reflection = r.reflectionProbeUsage, Layer = r.gameObject.layer };
                Parts.Add(k);
                switch (want)
                {
                    case CigaretteShadingTest.NoShadowsOnIt:
                        r.receiveShadows = false;
                        break;
                    case CigaretteShadingTest.NoProbes:
                        r.lightProbeUsage = LightProbeUsage.Off;
                        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                        break;
                    case CigaretteShadingTest.OtherLayer:
                        r.gameObject.layer = 0;
                        break;
                    case CigaretteShadingTest.NoTint:
                        k.Block = new MaterialPropertyBlock();
                        r.GetPropertyBlock(k.Block);
                        r.SetPropertyBlock(null);
                        break;
                    default:
                        var m = k.Own = (new Material(want == CigaretteShadingTest.StandardShader && standard != null ? standard : r.sharedMaterial)).KeepLoaded();
                        if (want == CigaretteShadingTest.StandardShader && r.sharedMaterial.HasProperty("_MainTex"))
                        {
                            m.mainTexture = r.sharedMaterial.mainTexture;
                        }

                        if (want == CigaretteShadingTest.FlatNormals && m.HasProperty("_BumpMap"))
                        {
                            m.SetTexture("_BumpMap", ToolLook.FlatNormal);
                        }

                        foreach (var p in new[] { "_SpecColor", "_ReflectColor" })
                        {
                            if (want == CigaretteShadingTest.NoShine && m.HasProperty(p))
                            {
                                m.SetColor(p, UMath.ColorBlack);
                            }
                        }

                        r.sharedMaterial = m;
                        break;
                }
            }

            SmokerPlugin.Logger.LogInfo($"Smoker: cigarette shading test {want} on {cigarette.name}, {Parts.Count} parts");
        }

        public static void Restore()
        {
            foreach (var k in Parts)
            {
                if (k.Part != null)
                {
                    if (k.Own != null && Il2CppHelpers.Same(k.Part.sharedMaterial, k.Own))
                    {
                        k.Part.sharedMaterial = k.Material;         // (a smoke since has dressed it again: that stays)
                    }

                    k.Part.receiveShadows = k.Shadows;
                    k.Part.lightProbeUsage = k.Light;
                    k.Part.reflectionProbeUsage = k.Reflection;
                    k.Part.gameObject.layer = k.Layer;
                    if (k.Block != null)
                    {
                        k.Part.SetPropertyBlock(k.Block);
                    }
                }

                if (k.Own != null)
                {
                    Object.Destroy(k.Own);
                }
            }

            Parts.Clear();
            _on = null;
            _as = CigaretteShadingTest.Normal;
        }
    }
}
