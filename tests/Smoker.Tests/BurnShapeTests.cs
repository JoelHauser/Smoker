using System;
using System.Linq;
using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The burning end (CigaretteArt.Burn): sound meshes, irregular but steady, never popping.</summary>
    public class BurnShapeTests
    {
        private static CigaretteArt.Mesh[] All(float burnt, float length, int seed, int shape = 0) => new[]
        {
            CigaretteArt.BurnChar(burnt, seed), CigaretteArt.BurnCoal(burnt, seed), CigaretteArt.BurnAsh(burnt, length, length * 0.08f, 0.6f, seed, shape),
        };

        [Fact]
        public void EveryNumberIsFiniteAndEveryNormalFacesOut()
        {
            for (var seed = 101; seed < 3000; seed += 487)
            foreach (var burnt in new[] { 0f, 0.2f, 0.64f })
            foreach (var length in new[] { 0.7f, 1f, 3f, 8f, 12f, 17f })
            foreach (var m in All(burnt, length, seed, seed % 5))
            {
                Assert.All(m.Vertices.Concat(m.Normals).Concat(m.Uvs), x => Assert.False(float.IsNaN(x) || float.IsInfinity(x)));
                Assert.All(m.Uvs, x => Assert.InRange(x, -0.001f, 1.001f));
                var facing = 0;
                for (var i = 0; i < m.Count; i++)
                {
                    var r = (float)Math.Sqrt(m.Vertices[i * 3] * m.Vertices[i * 3] + m.Vertices[i * 3 + 1] * m.Vertices[i * 3 + 1]);
                    Assert.InRange(r, 0f, 0.0056f);
                    var d = m.Normals[i * 3] * m.Vertices[i * 3] + m.Normals[i * 3 + 1] * m.Vertices[i * 3 + 1] + m.Normals[i * 3 + 2] * (m.Vertices[i * 3 + 2] + 0.001f);
                    facing += d > -1e-5f ? 1 : 0;
                }

                Assert.True(facing > m.Count * 0.97f, $"{facing} of {m.Count} face out (seed {seed}, burnt {burnt}, length {length})");
            }
        }

        [Fact]
        public void TheBurnLineIsUnevenAndDifferentPerCigarette()
        {
            float[] Line(int seed, float burnt) => Enumerable.Range(0, 64).Select(i => CigaretteArt.Front(i / 64f, burnt, seed)).ToArray();
            var spread = Line(500, 0.3f).Max() - Line(500, 0.3f).Min();
            Assert.InRange(spread, 0.35f, 1.6f);
            Assert.True(Line(500, 0.3f).Zip(Line(803, 0.3f), (a, b) => Math.Abs(a - b)).Average() > 0.08f);
            // round the wrap it meets itself
            Assert.True(Math.Abs(CigaretteArt.Front(0f, 0.3f, 500) - CigaretteArt.Front(0.9999f, 0.3f, 500)) < 0.02f);
        }

        [Fact]
        public void AMeshRefilledInPlaceIsTheFreshOne()
        {
            var scratch = new CigaretteArt.Mesh();
            for (var burnt = 0f; burnt < 0.64f; burnt += 0.09f)
            {
                var length = 1f + 5f * burnt;
                Same(CigaretteArt.BurnChar(burnt, 611), CigaretteArt.BurnChar(burnt, 611, scratch, true), true);
                Same(CigaretteArt.BurnCoal(burnt, 611), CigaretteArt.BurnCoal(burnt, 611, scratch, false), false);
                Same(CigaretteArt.BurnAsh(burnt, length, 0.2f, 0.6f, 611, 2), CigaretteArt.BurnAsh(burnt, length, 0.2f, 0.6f, 611, 2, scratch, true), true);
            }

            void Same(CigaretteArt.Mesh fresh, CigaretteArt.Mesh refilled, bool faces)
            {
                Assert.Equal(fresh.Vertices, refilled.Vertices);
                Assert.Equal(fresh.Normals, refilled.Normals);
                Assert.Equal(fresh.Uvs, refilled.Uvs);
                Assert.Single(refilled.Submeshes);
                Assert.Equal(faces ? fresh.Submeshes[0] : new System.Collections.Generic.List<int>(), refilled.Submeshes[0]);
            }
        }

        [Fact]
        public void ItNeverPops()
        {
            // one rebuild's worth of a 12 s smoke (the quickest): 0.12 s of it
            var step = 0.64f * 0.12f / 12f;
            for (var burnt = 0.02f; burnt < 0.62f; burnt += 0.05f)
            {
                var length = 1f + 5f * burnt;
                var a = All(burnt, length, 611);
                var b = All(burnt + step, length + 5f * step, 611);
                for (var k = 0; k < 3; k++)
                {
                    var worst = Enumerable.Range(0, a[k].Count).Max(i => Math.Sqrt(Enumerable.Range(0, 3).Sum(c => Math.Pow(a[k].Vertices[i * 3 + c] - b[k].Vertices[i * 3 + c], 2)))) * 1000;
                    Assert.True(worst < 0.25, $"mesh {k} at {burnt:0.00}: a point moves {worst:0.00} mm in one step");
                }
            }
        }

        [Fact]
        public void CharCoalAndAshMeet()
        {
            foreach (var seed in new[] { 101, 900, 2222 })
            {
                var m = All(0.3f, 3f, seed);
                // the char's edge reaches into the coal all the way round, and the coal covers the ash's foot
                for (var j = 0; j < 44; j++)
                {
                    var charEnd = m[0].Vertices[(8 * 45 + j) * 3 + 2];
                    float coal0 = m[1].Vertices[j * 3 + 2], coal1 = m[1].Vertices[(5 * 45 + j) * 3 + 2];
                    var foot = m[2].Vertices[j * 3 + 2];
                    Assert.True(charEnd > coal0 && foot < coal1, $"gap at {j}: char {charEnd}, coal {coal0}..{coal1}, ash {foot}");
                }
            }
        }
    
        /// <summary>A long ash (Joel 2026-12-04: it builds up to 10-17 mm now) keeps its map running: no stretch of it clamped to one band
        /// of the map, and no jump in it (mirrored past AshMapMm).</summary>
        [Fact]
        public void TheAshMapRunsOnPastItsLength()
        {
            float last = CigaretteArt.AshMapV(0f);
            for (var z = 0.05f; z < 20f; z += 0.05f)
            {
                var v = CigaretteArt.AshMapV(z);
                Assert.InRange(v, 0f, 1f);
                Assert.True(Math.Abs(v - last) < 0.05f / CigaretteArt.AshMapMm + 1e-4f, $"jump at {z}");
                last = v;
            }

            // over any 3 mm of a 17 mm ash the map moves (it never sits on one row)
            for (var z = 0f; z < 14f; z += 0.5f)
            {
                Assert.True(Math.Abs(CigaretteArt.AshMapV(z + 3f) - CigaretteArt.AshMapV(z)) > 0.01f ||
                            Math.Abs(CigaretteArt.AshMapV(z + 1.5f) - CigaretteArt.AshMapV(z)) > 0.01f, $"{z}");
            }
        }
}
}
