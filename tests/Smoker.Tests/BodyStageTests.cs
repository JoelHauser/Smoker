using System;
using Smoker.Client;
using UnityEngine;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>Smoking seen from outside (BodyStage): the numbers of the offline renderer that was looked at (.work/tp/tp.py), and what must
    /// hold whatever the clip does.</summary>
    public class BodyStageTests
    {
        private static readonly Vector3 Bone = new Vector3(0.04156f, 0.03212f, 0.05407f);
        private static readonly Quaternion BoneTurn = new Quaternion(-0.70711f, 0f, 0f, 0.70711f);

        private static Quaternion Yaw(float deg) => new Quaternion(0f, (float)Math.Sin(deg * Math.PI / 360), 0f, (float)Math.Cos(deg * Math.PI / 360));

        private static void Near(Vector3 a, Vector3 b, float eps = 1e-4f) =>
            Assert.True((a - b).magnitude < eps, $"({a.x}, {a.y}, {a.z}) is not ({b.x}, {b.y}, {b.z})");

        [Theory]
        // the Gavan's smoke at 3 s (at the lips) and 33 s (lowered), its light-up at 2 s and 8 s
        [InlineData(0.05339f, -0.04175f, 0.15110f, 0.07800f, -0.12390f, 0.57807f, -0.80275f, 0.05628f, -0.04193f, 0.16067f)]
        [InlineData(0.01040f, -0.07685f, 0.31010f, -0.07285f, -0.19625f, 0.23983f, -0.94798f, 0.05447f, -0.01972f, 0.15598f)]
        [InlineData(0.04111f, -0.11509f, 0.43618f, 0.29303f, -0.04232f, -0.03310f, -0.95459f, 0.05809f, 0.04584f, 0.17186f)]
        [InlineData(0.12061f, 0.00249f, 0.40767f, -0.56007f, 0.11362f, 0.46231f, -0.67799f, 0.05732f, 0.03191f, 0.16848f)]
        public void TheClipsMouthAsTheRendererHadIt(float x, float y, float z, float qx, float qy, float qz, float qw, float tx, float ty, float tz)
        {
            var p = SmokableProfile.Robusto;
            BodyStage.ClipMouth(Bone, BoneTurn, out var axes, out var mouth);
            Near(axes * Vector3.up, new Vector3(0.05366f, 0.97051f, 0.23501f));
            Near(axes * Vector3.forward, new Vector3(0.11679f, -0.23984f, 0.96376f));
            var held = BodyStage.HeldAt(new Vector3(x, y, z), new Quaternion(qx, qy, qz, qw), 0f, p.GripZ, p.Length, p.LipDepth);
            BodyStage.Near((held - mouth).magnitude, out var at, out var away);
            Near(BodyStage.Anchor(mouth, held, axes, at, away), new Vector3(tx, ty, tz), 1.2e-3f);      // (its mouth is 1 mm to the right: preview.py)
        }

        [Fact]
        public void AtTheMouthTheThingItselfIsOnTheLips()
        {
            BodyStage.ClipMouth(Bone, BoneTurn, out var axes, out var mouth);
            var held = mouth + new Vector3(0.01f, -0.005f, 0.03f);
            BodyStage.Near((held - mouth).magnitude, out var at, out var away);
            Assert.Equal(1f, at);
            Assert.Equal(0f, away);
            Near(BodyStage.Anchor(mouth, held, axes, at, away), held, 1e-6f);
        }

        [Fact]
        public void TheAnchorNeverJumps()
        {
            BodyStage.ClipMouth(Bone, BoneTurn, out var axes, out var mouth);
            var last = Vector3.zero;
            for (var i = 0; i <= 500; i++)
            {
                var held = mouth + axes * new Vector3(0f, -0.6f, 0.8f) * (i * 0.001f);
                BodyStage.Near((held - mouth).magnitude, out var at, out var away);
                var now = BodyStage.Anchor(mouth, held, axes, at, away);
                Assert.True(i == 0 || (now - last).magnitude < 0.003f, $"{i} mm: {(now - last).magnitude * 1000f} mm");
                last = now;
            }
        }

        [Theory]
        [InlineData(-35f, 0.006f)]
        [InlineData(-48f, 0.010f)]
        [InlineData(0f, 0.010f)]
        public void TheArmedPlaceIsTheCornerOfTheMouth(float yaw, float depth)
        {
            var rot = Yaw(yaw);
            var pos = new Vector3(-0.034f, -0.08f, 0.12f);
            BodyStage.Corner(pos, rot, depth, out var shift, out var turn);
            var q = Yaw(turn);
            var side = yaw < 0f ? 1f : 0f;
            Near(shift + q * (pos + rot * new Vector3(0f, 0f, depth)), ArmedSide.Mouth + new Vector3(-0.012f, 0f, -0.004f) * side);
            Near(q * (rot * Vector3.forward), Yaw(yaw * 0.5f) * Vector3.forward);
        }

        [Fact]
        public void AnotherPlayersCigarMeetsTheLipsAndStaysInTheFingers()
        {
            const float lipZ = 0.042f;
            var rng = new System.Random(3);
            float R(float a) => ((float)rng.NextDouble() * 2f - 1f) * a;
            for (var i = 0; i < 2000; i++)
            {
                var dir = new Vector3(R(1f), R(1f), R(1f)).normalized;
                var lips = new Vector3(R(0.2f), R(0.2f), R(0.2f));
                BodyStage.ToLips(Vector3.zero, dir, lips, lipZ, out var turn, out var slide);
                Assert.True(Math.Abs(slide) <= 0.0251f);
                Assert.True(Vector3.Dot(turn * dir, dir) > Math.Cos(35.1 * Math.PI / 180));
                if ((dir * lipZ * -1f - lips).magnitude > 0.1f)
                {
                    Assert.Equal(0f, slide);
                }
            }

            // 1 cm off: on the lips exactly
            var near = new Vector3(0.008f, 0.004f, -0.047f);
            BodyStage.ToLips(Vector3.zero, Vector3.forward, near, lipZ, out var t, out var s);
            Near(t * Vector3.forward * (s - lipZ), near, 1e-3f);
        }
    }
}
