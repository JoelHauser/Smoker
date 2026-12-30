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

        /// <summary>A burning flame is shown every frame, whatever its renderer says: another mod may have switched it on already, and it then
        /// stayed on KeepHidden's list, put out just before each frame was drawn (Total Optimization, 2026-12-29: no lighter had a flame).</summary>
        [Fact]
        public void ABurningFlameIsAlwaysTakenOffTheHiddenList()
        {
            Assert.Contains(("KeepHidden", "Show"), Il.Members("FlameFx", Il.Calls, "Tick"));
            Assert.DoesNotContain(("Renderer", "get_enabled"), Il.Members("FlameFx", Il.Calls, "Tick"));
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

        /// <summary>The SurvL's flame stands on its port: the cone is there from the nozzle and the bright core starts just over it (2026-12-26: both
        /// began a third to half way up, and the flame seemed to burn beside the port).</summary>
        [Fact]
        public void TheTorchStandsOnItsPort()
        {
            var style = FlameStyle.For(FlameKind.Jet);
            Assert.True(style.Rooted);
            var (v, c, _, _) = Run(FlameKind.Jet, default, 0f);
            var perLayer = FlameFx.Verts / FlameFx.Layers;
            var cone = perLayer * 3;
            Assert.True(((v[cone] + v[cone + 1]) * 0.5f).magnitude < 1e-4f, $"the cone starts at {v[cone]}");
            Assert.True(c[cone].a > 0.5f, $"the cone's alpha at the nozzle is {c[cone].a:0.00}");
            Assert.True(v[perLayer * 2].y < 0.0025f, $"the core starts {v[perLayer * 2].y * 1000f:0.0} mm up");
        }

        // the tip as the light-ups hold it (installed bundle, every variant: 1.6-2.5 cm over the root, within 2.5 mm of its axis,
        // the cigarette pitched up ~26 deg and pointing away from the eye)
        private static FlameTip TipAt(float height, float off = 0.0019f) => new FlameTip
        {
            Valid = true,
            Offset = new Vector3(off, height, 0.0006f),
            Axis = new Vector3(0.12f, 0.44f, 0.89f).normalized,
            Radius = 0.0039f,
        };

        private static readonly Vector3 ToEye = new Vector3(0.01f, 0.03f, -0.11f);

        private static (Vector3[] v, Color[] c, float e, float near) Run(FlameKind kind, FlameTip tip, float pull, float t = 10.37f, float since = 1.2f)
        {
            var v = new Vector3[FlameFx.Verts];
            var c = new Color[FlameFx.Verts];
            var e = FlameFx.Shape(t, since, Vector3.up, Vector3.zero, ToEye, v, c, FlameStyle.For(kind), 37f, 1f, 0f, 1f, tip, pull, out var near);
            return (v, c, e, near);
        }

        [Theory]
        [MemberData(nameof(Kinds))]
        public void TipInTheFlameStaysFiniteAndVisible(int kindValue)
        {
            var kind = (FlameKind)kindValue;
            var h = FlameStyle.For(kind).Height;
            foreach (var height in new[] { 0f, 0.3f * h, 0.6f * h, 0.75f * h, h, 1.4f * h })
            {
                foreach (var pull in new[] { 0f, 0.5f, 1f })
                {
                    for (var f = 0; f < 120; f += 7)
                    {
                        var (v, c, e, _) = Run(kind, TipAt(height, f % 2 == 0 ? 0f : 0.0019f), pull, 10f + f / 60f, f / 60f);
                        Assert.False(float.IsNaN(e) || float.IsInfinity(e), $"{kind}: energy {e}");
                        for (var i = 0; i < v.Length; i++)
                        {
                            Assert.False(float.IsNaN(v[i].x) || float.IsNaN(v[i].y) || float.IsNaN(v[i].z) || float.IsInfinity(v[i].y) || float.IsNaN(c[i].a),
                                $"{kind}: vertex {i} {v[i]} alpha {c[i].a} with the tip {height:0.000} m up, pull {pull}");
                        }
                    }
                }
            }
        }

        [Theory]
        [MemberData(nameof(Kinds))]
        public void ATipBesideTheFlameChangesNothing(int kindValue)
        {
            var kind = (FlameKind)kindValue;
            var plain = Run(kind, default, 0f);
            var beside = Run(kind, TipAt(0.6f * FlameStyle.For(kind).Height, 0.05f), 1f);
            Assert.Equal(0f, beside.near);
            Assert.Equal(plain.e, beside.e);
            Assert.Equal(plain.v, beside.v);
            Assert.Equal(plain.c, beside.c);
        }

        [Theory]
        [InlineData((int)FlameKind.Gas, 0.0173f)]
        [InlineData((int)FlameKind.Petrol, 0.0225f)]
        [InlineData((int)FlameKind.Jet, 0.0207f)]
        public void TheTipIsWrappedNotThePaper(int kindValue, float height)
        {
            var kind = (FlameKind)kindValue;
            const float r = 0.0039f;
            var (v, c, _, near) = Run(kind, TipAt(height), 1f);
            Assert.True(near > 0.9f, $"{kind}: the tip at {height * 100:0.00} cm should be in the flame (near {near:0.00})");
            var eye = ToEye.normalized;
            var perLayer = FlameFx.Verts / FlameFx.Layers;
            float widest = 0f, forward = 0f, mostForward = 0f;
            for (var k = perLayer; k < perLayer * 2; k += 2)       // the body
            {
                var mid = (v[k] + v[k + 1]) * 0.5f;
                var half = (v[k + 1] - v[k]).magnitude * 0.5f;
                if (Mathf.Abs(mid.y - height) < 0.004f && c[k].a > 0.05f)
                {
                    widest = Mathf.Max(widest, half);
                    forward = Mathf.Max(forward, Vector3.Dot(mid - new Vector3(0.0019f, mid.y, 0.0006f), eye));
                }
            }

            for (var k = 0; k < v.Length; k++)
            {
                mostForward = Mathf.Max(mostForward, Vector3.Dot(v[k] - new Vector3(0.0019f, v[k].y, 0.0006f), eye));
            }

            Assert.True(widest > r * 1.2f, $"{kind}: round the tip the flame is {widest * 2000:0.0} mm wide: it should lick past the cigarette's sides");
            Assert.True(forward > r * 0.4f, $"{kind}: the flame at the tip comes {forward * 1000:0.0} mm forward: it should cover the coal's face");
            // the paper begins 5.3 mm behind the tip, ~4.5 mm nearer the eye: nothing comes that far forward
            Assert.True(mostForward < r, $"{kind}: a flame vertex comes {mostForward * 1000:0.0} mm forward of the tip: over the paper");
        }

        [Theory]
        [InlineData((int)FlameKind.Gas, 0.0173f)]
        [InlineData((int)FlameKind.Jet, 0.0207f)]
        public void ADrawPullsItTallerButNotOversized(int kindValue, float height)
        {
            var kind = (FlameKind)kindValue;
            float Top((Vector3[] v, Color[] c, float e, float near) r)
            {
                var top = 0f;
                for (var i = FlameFx.Verts / FlameFx.Layers; i < FlameFx.Verts / FlameFx.Layers * 2; i++)
                {
                    top = Mathf.Max(top, r.v[i].y);
                }

                return top;
            }

            var plain = Top(Run(kind, default, 0f));
            var resting = Top(Run(kind, TipAt(height), 0f));
            var drawing = Top(Run(kind, TipAt(height), 1f));
            Assert.InRange(resting / plain, 0.97f, 1.03f);                     // no draw: as tall as ever (the cap leans toward the eye)
            Assert.True(drawing > plain * 1.04f, $"{kind}: a draw should pull it taller ({drawing / plain:0.000}x)");
            Assert.True(drawing < plain * (FlameStyle.For(kind).Stretch + 0.05f), $"{kind}: {drawing / plain:0.000}x is oversized");
        }

        [Fact]
        public void TheDrawsPullIsQuickInSlowerOut()
        {
            var p = 0f;
            for (var i = 0; i < 6; i++)
            {
                p = FlameFx.PullStep(p, true, 1f / 60f);
            }

            Assert.InRange(p, 0.6f, 0.66f);                                    // 63% in 0.1 s
            var q = 1f;
            for (var i = 0; i < 12; i++)
            {
                q = FlameFx.PullStep(q, false, 1f / 60f);
            }

            Assert.InRange(q, 0.34f, 0.40f);                                   // 37% left after 0.2 s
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
