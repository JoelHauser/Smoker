using System;
using Smoker.Client;
using UnityEngine;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>FlameFx.Shape for every flame kind over its first seconds: the mesh must stay finite (one NaN vertex and
    /// Unity drops the whole mesh) and visible (a misused Mathf.SmoothStep once capped every alpha under 0.02). Both bugs
    /// shipped once and only the game showed them.</summary>
    public class FlameTests
    {
        // (FlameKind is internal; xunit's signatures must be public)
        public static TheoryData<int> Kinds()
        {
            var d = new TheoryData<int>();
            foreach (var k in Enum.GetValues(typeof(FlameKind)))
            {
                d.Add((int)k);
            }

            return d;
        }

        [Theory]
        [MemberData(nameof(Kinds))]
        public void ShapeStaysFiniteAndVisible(int kindValue)
        {
            var kind = (FlameKind)kindValue;
            var style = FlameStyle.For(kind);
            var verts = new Vector3[FlameFx.Verts];
            var colors = new Color[FlameFx.Verts];
            // per layer (0 halo, 1 body, 2 core, 3 blue cup): one transparent layer hides behind the others in an overall max
            var perLayer = FlameFx.Verts / FlameFx.Layers;
            var maxAlpha = new float[FlameFx.Layers];
            for (var f = 0; f < 300; f++)
            {
                var t = 10f + f / 60f;
                var since = f / 60f;
                var energy = FlameFx.Shape(t, since, Vector3.up, new Vector3(0.1f, 0f, 0f), new Vector3(0f, 0.02f, -0.11f),
                    verts, colors, style, 37f, 1f);
                Assert.False(float.IsNaN(energy) || float.IsInfinity(energy), $"{kind}: energy {energy} at {since:0.00}s");
                for (var i = 0; i < verts.Length; i++)
                {
                    var v = verts[i];
                    Assert.False(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z),
                        $"{kind}: vertex {i} is {v} at {since:0.00}s");
                    Assert.False(float.IsNaN(colors[i].a), $"{kind}: alpha of vertex {i} is NaN at {since:0.00}s");
                    if (since > 0.5f)
                    {
                        maxAlpha[i / perLayer] = Mathf.Max(maxAlpha[i / perLayer], colors[i].a);
                    }
                }
            }

            // the body and the core carry the flame; the halo is meant to be faint, the cup only shows on blue-rooted kinds
            Assert.True(maxAlpha[1] > 0.25f, $"{kind}: the body's strongest alpha is {maxAlpha[1]:0.000}: the flame would barely show");
            Assert.True(maxAlpha[2] > 0.15f, $"{kind}: the core's strongest alpha is {maxAlpha[2]:0.000}");
        }

        [Fact]
        public void EdgeIsGlslSmoothstep()
        {
            Assert.Equal(0f, FlameFx.Edge(0.7f, 1f, 0.5f));
            Assert.Equal(1f, FlameFx.Edge(0.7f, 1f, 1.2f));
            Assert.Equal(0.5f, FlameFx.Edge(0f, 1f, 0.5f), 4);
        }
    }
}
