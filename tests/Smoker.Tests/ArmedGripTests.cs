using Smoker.Client;
using UnityEngine;
using Xunit;

namespace Smoker.Tests
{
    public class ArmedGripTests
    {
        private static readonly Vector3 Dir = new Vector3(-0.55f, -0.10f, 0.83f) * (1f / (float)System.Math.Sqrt(0.55 * 0.55 + 0.01 + 0.83 * 0.83));
        private static readonly Vector3 Grip = new Vector3(-0.043f, -0.061f, 0.103f);

        private static Quaternion Q(float x, float y, float z, float w)
        {
            var n = (float)System.Math.Sqrt(x * x + y * y + z * z + w * w);
            return new Quaternion(x / n, y / n, z / n, w / n);
        }

        private static void Near(Vector3 a, Vector3 b, float eps = 1e-4f) =>
            Assert.True((a - b).magnitude < eps, $"({a.x}, {a.y}, {a.z}) is not ({b.x}, {b.y}, {b.z})");

        [Theory]
        [InlineData(0, 0.79f)]
        [InlineData(1, 0.79f)]
        [InlineData(2, 0.79f)]
        [InlineData(0, 0.65f)]
        [InlineData(1, 0.65f)]
        [InlineData(2, 1f)]
        public void TheDrawnHandHoldsTheCigaretteWhereTheLipsDo(int g, float k)
        {
            // the IK's palm, squashed as the game then draws it, has the grip point and the shaft exactly on the cigarette's,
            // whichever way the player looks
            foreach (var head in new[] { Quaternion.identity, Q(0.1f, 0.6f, -0.2f, 0.7f) })
            {
                var axis = head * (new Vector3(0.05f, -0.12f, 1f) * (1f / (float)System.Math.Sqrt(0.0025 + 0.0144 + 1)));
                ArmedGrip.PalmFor(g, head * Grip, head * Dir, head, axis, k, out var pos, out var rot);
                Near(ArmedGrip.Squash(pos + rot * ArmedGrip.GripPoint(g), axis, k), head * Grip);
                var shaft = ArmedGrip.Squash(rot * ArmedGrip.ShaftIn(g), axis, k);
                Near(shaft * (1f / shaft.magnitude), head * Dir, 2e-3f);
            }
        }

        [Fact]
        public void SquashAndUnsquashUndoEachOther()
        {
            var axis = new Vector3(0f, 0.6f, 0.8f);
            var v = new Vector3(0.1f, -0.2f, 0.3f);
            Near(ArmedGrip.Unsquash(ArmedGrip.Squash(v, axis, 0.79f), axis, 0.79f), v);
        }

        [Fact]
        public void TheDetourStartsAndEndsOnTheWay()
        {
            Near(ArmedGrip.Detour(0, 0f, Quaternion.identity, Vector3.up), Vector3.zero);
            Near(ArmedGrip.Detour(0, 1f, Quaternion.identity, Vector3.up), Vector3.zero);
            Assert.Equal(0f, ArmedGrip.Turn(0f));
            Assert.Equal(1f, ArmedGrip.Turn(1f));
            // off the weapon first: it has lifted before it is a tenth of the way
            Assert.True(ArmedGrip.Detour(0, 0.08f, Quaternion.identity, Vector3.up).y > 0.02f);
        }

        [Fact]
        public void EveryFingerRotationIsARotation()
        {
            for (var g = 0; g < 3; g++)
            for (var d = 0; d < 5; d++)
            for (var j = 0; j < 3; j++)
            {
                var q = ArmedGrip.Fingers[g, d, j];
                Assert.InRange(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w, 0.999f, 1.001f);
            }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void TheTurnToTheMouthStartsAndEndsOnItsPosesAndNeverJumps(int g)
        {
            // a weapon's grip and one a hair off it, half a turn from the mouth: the same way round for both
            var mouth = Q(0.3f, -0.5f, 0.8f, -0.1f);
            foreach (var live in new[] { Q(0.1f, 0.8f, 0.5f, 0.2f), Q(-0.6f, 0.2f, 0.1f, 0.7f) })
            {
                Assert.True(Same(ArmedGrip.Turned(g, live, mouth, Quaternion.identity, 0f), live));
                Assert.True(Same(ArmedGrip.Turned(g, live, mouth, Quaternion.identity, 1f), mouth));
                var last = live;
                for (var i = 1; i <= 200; i++)
                {
                    var q = ArmedGrip.Turned(g, live, mouth, Quaternion.identity, i / 200f);
                    Assert.True(Degrees(q, last) < 4f, $"{Degrees(q, last)} deg in one step at {i}");
                    last = q;
                }
            }
        }

        private static float Degrees(Quaternion a, Quaternion b) =>
            2f * (float)(System.Math.Acos(System.Math.Min(1.0, System.Math.Abs(a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w))) * 180.0 / System.Math.PI);

        private static bool Same(Quaternion a, Quaternion b) => Degrees(a, b) < 0.2f;
    }
}
