using System;
using System.Collections.Generic;
using Smoker.Client;
using UnityEngine;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The 2026-11-26 visual pass's logic: the smoke's light (it read 0.002 on a lit Factory and drew the smoke at 6%
    /// brightness), the coal's response to a drag, the flame catching and going out, and the pack faces layout.</summary>
    public class VisualTests
    {
        private const float Dt = 1f / 60f;

        // --- smoke light ---------------------------------------------------------------------------------------------

        [Fact]
        public void UntrustworthyLightReadingsGiveAMiddleGreyNotBlack()
        {
            // the raid log's reading: light probes 0.002, no ambient, no sun
            var (colour, alpha) = SmokeShade.Map(SmokeShade.Light(0.002f, 0f, 0f));
            Assert.True(colour >= 0.75f, $"colour {colour}: smoke in a lit room drawn this dark reads as dark blots");
            Assert.True(alpha >= 0.8f, $"alpha {alpha}");
            Assert.Equal(SmokeShade.Unknown, SmokeShade.Level(0.002f));
        }

        [Fact]
        public void SmokeIsNeverBlackNorBrighterThanItsAlbedo()
        {
            for (var l = 0f; l < 5f; l += 0.01f)
            {
                var (colour, alpha) = SmokeShade.Map(l);
                Assert.InRange(colour, 0.55f, 1f);
                Assert.InRange(alpha, 0.65f, 1f);
            }
        }

        [Fact]
        public void BrighterAirNeverDarkensTheSmokeOnceTheReadingIsTrusted()
        {
            var last = -1f;
            for (var l = SmokeShade.Trust; l < 3f; l += 0.005f)
            {
                var (colour, _) = SmokeShade.Map(l);
                Assert.True(colour >= last - 1e-6f, $"colour fell from {last} to {colour} at light {l}");
                last = colour;
            }

            Assert.True(SmokeShade.Map(0.03f).Colour < SmokeShade.Map(1f).Colour, "a dim but trusted place should draw dimmer smoke than daylight");
        }

        [Fact]
        public void TheSunCountsOnlyWhenItReachesTheSmoke()
        {
            // the caller passes 0 for a blocked sun; an open sun lifts the light above the probes alone
            Assert.True(SmokeShade.Light(0.05f, 0.02f, 1.2f) > SmokeShade.Light(0.05f, 0.02f, 0f));
            Assert.Equal(0.08f, SmokeShade.Light(0.05f, 0.08f, 0f), 5);
        }

        // --- ember ---------------------------------------------------------------------------------------------------

        [Fact]
        public void TheCoalBrightensSmoothlyOnADragAndSettlesSlowly()
        {
            var e = new EmberResponse();
            var maxStep = 0f;
            var last = 0f;
            var at = new Dictionary<int, float>();
            // 1.5 s drag, then 3 s at rest
            for (var f = 0; f < 270; f++)
            {
                e.Step(f < 90, Dt);
                maxStep = Math.Max(maxStep, Math.Abs(e.Glow - last));
                last = e.Glow;
                at[f] = e.Glow;
            }

            Assert.True(at[0] < 0.02f, $"glow {at[0]} after one frame: a drag must not switch the coal on");
            Assert.True(at[5] < at[11] && at[11] < at[23], "the glow must keep rising through the start of a drag");
            Assert.True(at[35] > 0.8f, $"glow {at[35]} 0.6 s into a drag: too slow");
            Assert.True(maxStep < 0.08f, $"the glow jumped {maxStep} in one frame");
            Assert.True(at[95] > 0.85f, $"glow {at[95]} right after the drag: it should not drop at once");
            Assert.True(at[90 + 150] < 0.15f, $"glow {at[240]} 2.5 s after the drag: should have settled");
            Assert.True(at[90 + 30] > at[90 + 60] && at[90 + 60] > at[90 + 120], "the glow must fade steadily after a drag");
        }

        [Fact]
        public void TheCoalEmissionScalesWithTheSetting()
        {
            Assert.Equal(0f, EmberResponse.Emission(0.7f, 1f, 0f));
            Assert.Equal(2f * EmberResponse.Emission(0.7f, 0.5f, 1f), EmberResponse.Emission(0.7f, 0.5f, 2f), 4);
            Assert.True(EmberResponse.Emission(0.7f, 1f, 1f) > 5f * EmberResponse.Emission(0.7f, 0f, 1f), "a drag should flare the coal well above its rest glow");
        }

        [Fact]
        public void TheCoalGlowsAlongAWavyLineNotAcrossTheWholeRing()
        {
            // the ring's edges are dead charcoal, and the hottest row moves round the cigarette
            var edge = 0f;
            var peaks = new HashSet<int>();
            for (var i = 0; i < 64; i++)
            {
                var u = i / 64f;
                edge = Math.Max(edge, Math.Max(CigaretteArt.EmberHeat(u, 0.01f), CigaretteArt.EmberHeat(u, 0.99f)));
                var best = 0;
                var bestHeat = -1f;
                for (var j = 0; j < 32; j++)
                {
                    var h = CigaretteArt.EmberHeat(u, j / 31f);
                    if (h > bestHeat)
                    {
                        bestHeat = h;
                        best = j;
                    }
                }

                peaks.Add(best);
            }

            Assert.True(edge < 0.05f, $"the ring's edge glows at {edge}: a hard-edged band");
            Assert.True(peaks.Count >= 4, $"the hottest row is at only {peaks.Count} heights round the cigarette: a straight band");
        }

        // --- flame catching and going out ------------------------------------------------------------------------------

        public static TheoryData<int> Kinds()
        {
            var d = new TheoryData<int>();
            foreach (var k in Enum.GetValues(typeof(FlameKind)))
            {
                d.Add((int)k);
            }

            return d;
        }

        private static float MaxAlpha(FlameStyle st, float since, float dying)
        {
            var verts = new Vector3[FlameFx.Verts];
            var colors = new Color[FlameFx.Verts];
            FlameFx.Shape(10f, since, Vector3.up, Vector3.zero, new Vector3(0f, 0f, -0.1f), verts, colors, st, 37f, 1f, dying);
            var max = 0f;
            for (var i = 0; i < colors.Length; i++)
            {
                Assert.False(float.IsNaN(verts[i].x) || float.IsNaN(verts[i].y) || float.IsNaN(verts[i].z), $"vertex {i} NaN");
                max = Math.Max(max, colors[i].a);
            }

            return max;
        }

        [Theory]
        [MemberData(nameof(Kinds))]
        public void AFlameBloomsInRatherThanPoppingOn(int kindValue)
        {
            var st = FlameStyle.For((FlameKind)kindValue);
            var rise = FlameFx.Rise(st);
            Assert.InRange(rise, 0.035f, 0.12f);
            Assert.True(rise <= st.FlareTime, "the bloom must finish before the flare ends");
            Assert.Equal(0f, MaxAlpha(st, 0f, 0f), 4);
            Assert.True(MaxAlpha(st, rise * 0.3f, 0f) < MaxAlpha(st, rise * 1.5f, 0f), "the flame must get stronger through its bloom");
        }

        [Theory]
        [MemberData(nameof(Kinds))]
        public void AFlameDiesDownInsteadOfVanishing(int kindValue)
        {
            var st = FlameStyle.For((FlameKind)kindValue);
            Assert.InRange(st.OutTime, 0.05f, 0.35f);
            var lit = MaxAlpha(st, 2f, 0f);
            var half = MaxAlpha(st, 2f, 0.4f);
            var gone = MaxAlpha(st, 2f, 1f);
            Assert.True(half > 0.05f * lit && half < lit, $"part way out it should still show, dimmer ({half} of {lit})");
            Assert.Equal(0f, gone, 4);
        }

        // --- the pack faces layout -----------------------------------------------------------------------------------

        [Fact]
        public void PackFacesSitInsideTheTextureWithoutOverlapping()
        {
            var rects = new List<PackLayout.Rect>();
            foreach (var f in PackLayout.Faces)
            {
                var r = PackLayout.RectOf(f);
                Assert.True(r.U >= 0f && r.V >= 0f && r.U + r.W <= 1f && r.V + r.H <= 1f, $"{f} leaves the texture");
                foreach (var o in rects)
                {
                    var overlap = r.U < o.U + o.W && o.U < r.U + r.W && r.V < o.V + o.H && o.V < r.V + r.H;
                    Assert.False(overlap, $"{f} overlaps another face");
                }

                rects.Add(r);
            }

            // the front keeps the pack's real proportions (60.6 x 94.8 mm) and is far bigger than the atlas's ~76 x 118 px
            var front = PackLayout.RectOf(PackLayout.Face.Front);
            Assert.Equal(2f * PackLayout.HalfWidth / (2f * PackLayout.HalfHeight), front.W / front.H, 3);
            Assert.True(front.W * PackLayout.TextureSize > 300f, $"front only {front.W * PackLayout.TextureSize:0} px wide");
        }

        [Fact]
        public void PackBoxMatchesTheVanillaBoxAndFacesOutward()
        {
            var m = PackLayout.Box(-0.0303f, 0.0303f, 0f, 0.0273f, -0.0474f, 0.0474f);
            Assert.Equal(24, m.Count);
            var tris = m.Submeshes[0];
            Assert.Equal(36, tris.Count);
            for (var i = 0; i < m.Count; i++)
            {
                var p = m.At(i);
                Assert.InRange(p.X, -0.03031f, 0.03031f);
                Assert.InRange(p.Y, -0.00001f, 0.02731f);
                Assert.InRange(p.Z, -0.04741f, 0.04741f);
            }

            for (var k = 0; k < tris.Count; k += 3)
            {
                CigaretteArt.V3 a = m.At(tris[k]), b = m.At(tris[k + 1]), c = m.At(tris[k + 2]);
                var n = CigaretteArt.V3.Cross(b - a, c - a);
                Assert.True(CigaretteArt.V3.Dot(n, m.NormalAt(tris[k])) > 0f, $"triangle {k / 3} faces inward");
            }
        }

        [Fact]
        public void PackTextureUpIsTheLidOnEverySide()
        {
            var m = PackLayout.Box(-0.0303f, 0.0303f, 0f, 0.0273f, -0.0474f, 0.0474f);
            // faces 0..3 are Front, Back, +X, -X (4 vertices each): the vertex nearer the lid (-z) has the larger v
            for (var face = 0; face < 4; face++)
            {
                var lidV = float.MinValue;
                var bottomV = float.MaxValue;
                for (var k = face * 4; k < face * 4 + 4; k++)
                {
                    if (m.At(k).Z < 0f)
                    {
                        lidV = Math.Max(lidV, m.Uvs[k * 2 + 1]);
                    }
                    else
                    {
                        bottomV = Math.Min(bottomV, m.Uvs[k * 2 + 1]);
                    }
                }

                Assert.True(lidV > bottomV, $"{PackLayout.Faces[face]}: the lid end is at the bottom of its template area");
            }
        }

        [Fact]
        public void FrontIsTheIconsFace()
        {
            // the game's front (icon, inspect) is -y with the lid (-z) up; the sides fold onto it: the slot left of the
            // front is the -x side, right of it the +x side; the top's bottom edge and the bottom's top edge meet the front
            var front = PackLayout.Frame(PackLayout.Face.Front);
            Assert.Equal(-1f, front.Normal.Y, 4);
            Assert.Equal(-1f, front.Up.Z, 4);
            Assert.Equal(1f, front.Right.X, 4);
            Assert.Equal(1f, PackLayout.Frame(PackLayout.Face.Back).Normal.Y, 4);
            Assert.Equal(-1f, PackLayout.Frame(PackLayout.Face.PlusX).Normal.X, 4);
            Assert.Equal(1f, PackLayout.Frame(PackLayout.Face.MinusX).Normal.X, 4);
            Assert.Equal(1f, PackLayout.Frame(PackLayout.Face.Top).Up.Y, 4);
            Assert.Equal(-1f, PackLayout.Frame(PackLayout.Face.Bottom).Up.Y, 4);
        }

        [Fact]
        public void OnlyTheVanillaPackBoxIsReplaced()
        {
            Assert.True(PackLayout.IsPackBox(0.0606f, 0.0273f, 0.0948f));
            Assert.False(PackLayout.IsPackBox(0.0606f, 0.0273f, 0.0f));      // the shadow / collider meshes are flat or boxes of other sizes
            Assert.False(PackLayout.IsPackBox(0.05f, 0.0273f, 0.0948f));
        }
    }
}
