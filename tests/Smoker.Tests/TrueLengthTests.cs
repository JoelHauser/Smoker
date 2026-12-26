using System;
using Smoker.Client;
using UnityEngine;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The first-person cigarette's true-length correction (TrueLength): the same length whichever way it
    /// points under the game's FOV squash, the grip (or, in the lips, the tip) left where the clip put it, and the same
    /// numbers as the clip scripts' model (tools/clips/preview.py cig_scale / cig_local).</summary>
    public class TrueLengthTests
    {
        /// <summary>Quaternion.Euler without the engine (it is a native call): Z, then X, then Y, as Unity applies them.</summary>
        private static Quaternion Euler(float x, float y, float z) => Axis(Vector3.up, y) * Axis(Vector3.right, x) * Axis(Vector3.forward, z);

        private static Quaternion Axis(Vector3 a, float deg)
        {
            var h = deg * Mathf.Deg2Rad * 0.5f;
            var s = (float)Math.Sin(h);
            return new Quaternion(a.x * s, a.y * s, a.z * s, (float)Math.Cos(h));
        }

        private static Vector3 Squash(Vector3 v, float s) => new Vector3(v.x, v.y, v.z * s);

        /// <summary>Where cigarette-local point z is drawn, along the cigarette, in the root's (squashed) units.</summary>
        private static float DrawnAlong(Quaternion q, float s, float kz, float offset, float z) =>
            Squash(q * Vector3.forward, s).magnitude * (offset + kz * z);

        [Theory]
        [InlineData(1.0f)]
        [InlineData(0.79f)]
        [InlineData(0.65f)]
        public void SameLengthEveryWay(float s)
        {
            var rng = new System.Random(5);
            for (var i = 0; i < 2000; i++)
            {
                var q = Euler((float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 360f);
                var k = TrueLength.Factors(q, s);
                Assert.Equal(1f, Squash(q * Vector3.forward, s).magnitude * k.z, 4);
                Assert.Equal(1f, Squash(q * Vector3.right, s).magnitude * k.x, 4);
                Assert.Equal(1f, Squash(q * Vector3.up, s).magnitude * k.y, 4);
            }
        }

        [Fact]
        public void MatchesTheClipScriptsModel()
        {
            // preview.cig_scale / cig_local at SQUASH 0.79 for these rotations (x, y, z, w); anchor 0.029 since the 2026-11-27 V refit
            var cases = new[]
            {
                (new Quaternion(0.321634f, -0.214423f, 0.536056f, 0.750479f), new Vector3(1.095708f, 1.01224f, 1.107559f), -0.003119f),
                (Quaternion.identity, new Vector3(1f, 1f, 1.265823f), -0.007709f),
                (new Quaternion(0.707107f, 0f, 0f, 0.707107f), new Vector3(1f, 1.265823f, 1f), 0f),
            };
            foreach (var (q, k, offset) in cases)
            {
                var f = TrueLength.Factors(q, TrueLength.AuthoredSquash);
                Assert.Equal(k.x, f.x, 4);
                Assert.Equal(k.y, f.y, 4);
                Assert.Equal(k.z, f.z, 4);
                Assert.Equal(offset, TrueLength.Offset(f.z, f.z, 0f), 5);
                Assert.Equal(offset, TrueLength.Offset(f.z, f.z, 1f), 5);   // at the authored squash both anchors agree
            }
        }

        [Theory]
        [InlineData(1.0f)]
        [InlineData(0.65f)]
        public void GripStaysInTheFingersAndTipAtTheFlame(float s)
        {
            var q = Euler(-10f, 15f, 0f);    // pointing into the view, as in the lips
            var kz = TrueLength.Factors(q, s).z;
            var authored = TrueLength.Factors(q, TrueLength.AuthoredSquash).z;

            // in a hand: the grip point is drawn where the unscaled carrier puts it
            var grip = TrueLength.Offset(kz, authored, 0f);
            Assert.Equal(TrueLength.GripZ, grip + kz * TrueLength.GripZ, 5);

            // alone in the lips: the tip is where the clip (authored at 0.79) put it, at any squash
            var tip = TrueLength.Offset(kz, authored, 1f);
            Assert.Equal(TrueLength.GripZ + authored * (TrueLength.TipZ - TrueLength.GripZ), tip + kz * TrueLength.TipZ, 5);

            // and either way the cigarette is its true length
            Assert.Equal(TrueLength.TipZ, DrawnAlong(q, s, kz, grip, TrueLength.TipZ) - DrawnAlong(q, s, kz, grip, 0f), 4);
            Assert.Equal(TrueLength.TipZ, DrawnAlong(q, s, kz, tip, TrueLength.TipZ) - DrawnAlong(q, s, kz, tip, 0f), 4);
        }

        [Fact]
        public void LipsToHandAndBackIsTheSameCigarette()
        {
            // a light-up then repeated drags: the result is a function of the pose alone, so nothing builds up
            var q = Euler(-12f, 18f, 3f);
            var kz = TrueLength.Factors(q, 0.79f).z;
            var first = TrueLength.Offset(kz, kz, 0f);
            for (var drag = 0; drag < 50; drag++)
            {
                for (var w = 0f; w <= 1f; w += 0.05f)
                {
                    Assert.Equal(first, TrueLength.Offset(kz, kz, w), 6);
                }
            }
        }

        [Fact]
        public void TheOldSquashWasAFifthAtTheLips()
        {
            // the bug: drawn length at the lips vs across the view, before the correction (FOV 65)
            var lips = Squash(Euler(-14f, 10f, 0f) * Vector3.forward, 0.79f).magnitude;
            var across = Squash(Euler(0f, 90f, 0f) * Vector3.forward, 0.79f).magnitude;
            Assert.InRange(across - lips, 0.18f, 0.22f);
            Assert.Equal(1f, Math.Round(lips * TrueLength.Factors(Euler(-14f, 10f, 0f), 0.79f).z, 4));
        }

        [Fact]
        public void ACigarInItsBoxIsAsLongAsTheOnesBesideItAndGetsItsLengthAsItIsLifted()
        {
            // lying in the box, along the view: its true length is a sixth more than its neighbours are drawn
            var q = Euler(-14f, 4f, 0f);
            var k = TrueLength.Factors(q, 0.79f);
            Assert.True(k.z > 1.1f);
            var at = TrueLength.Offset(k.z, k.z, 0f);
            var (lying, mouth) = TrueLength.InBox(k, at, at, TrueLength.Whole(-1f));
            Assert.Equal(1f, lying.x, 5);
            Assert.Equal(1f, lying.y, 5);
            Assert.Equal(1f, lying.z, 5);
            Assert.Equal(at, mouth, 5);                 // its mouth end where the clip has it, all the way
            var last = 1f;
            for (var t = 0f; t <= 0.8f; t += 1f / 60f)
            {
                var (now, end) = TrueLength.InBox(k, at, at, TrueLength.Whole(t));
                Assert.InRange(now.z - last, -1e-5f, 0.015f);       // (under 2 mm of its foot a frame, less than it is moving by then)
                Assert.Equal(at, end, 5);
                last = now.z;
            }

            var (held, offset) = TrueLength.InBox(k, at, at, TrueLength.Whole(0.8f));       // held up (T_OUT): whole
            Assert.Equal(k.z, held.z, 5);
            Assert.Equal(at, offset, 5);
        }
    }
}
