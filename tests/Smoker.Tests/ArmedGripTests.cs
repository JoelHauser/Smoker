using Smoker.Client;
using UnityEngine;
using Xunit;

namespace Smoker.Tests
{
    public class ArmedGripTests
    {
        private static readonly Vector3 Grip = new Vector3(-0.14f, -0.078f, -0.055f);

        private static Quaternion Q(float x, float y, float z, float w)
        {
            var n = (float)System.Math.Sqrt(x * x + y * y + z * z + w * w);
            return new Quaternion(x / n, y / n, z / n, w / n);
        }

        private static void Near(Vector3 a, Vector3 b) =>
            Assert.True((a - b).sqrMagnitude < 1e-8f, $"({a.x}, {a.y}, {a.z}) is not ({b.x}, {b.y}, {b.z})");

        [Theory]
        [InlineData(0.3f, 0.5f, -0.2f, 0.7f)]
        [InlineData(-0.6f, 0.1f, 0.4f, 0.2f)]
        public void TheShaftMirrorsInsteadOfTurningRound(float x, float y, float z, float w)
        {
            var r = Q(x, y, z, w);
            ArmedGrip.Mirror(new Vector3(1f, 2f, 3f), r, out var p, out var l);
            Near(p, new Vector3(1f, 2f, -3f));
            var s = r * Vector3.forward;
            Near(l * Vector3.forward, new Vector3(s.x, s.y, -s.z));
        }

        [Theory]
        [InlineData(0.3f, 0.5f, -0.2f, 0.7f)]
        [InlineData(-0.6f, 0.1f, 0.4f, 0.2f)]
        public void TheLeftHandIsTheRightOnesMirrorImage(float x, float y, float z, float w)
        {
            var grip = Q(x, y, z, w);
            var cig = Q(0.1f, -0.3f, 0.05f, 0.9f);
            var shaft = cig * Vector3.forward;
            // the cigarette stays where the mirror puts it: no swing left
            ArmedGrip.PalmAtLips(Grip, grip, cig, Vector3.zero, new Vector3(-shaft.x, shaft.y, shaft.z), out var pos, out var rot);
            var right = cig * ArmedGrip.Conj(grip);
            var o = right * (Grip * -1f);
            Near(pos, new Vector3(-o.x, o.y, o.z));
            var fingers = right * Vector3.left;
            var palmar = right * Vector3.down;
            Near(rot * Vector3.left, new Vector3(-fingers.x, fingers.y, fingers.z));
            Near(rot * Vector3.down, new Vector3(-palmar.x, palmar.y, palmar.z));
        }

        [Fact]
        public void ThePalmFollowsTheCigaretteToTheCorner()
        {
            var grip = Q(0.3f, 0.5f, -0.2f, 0.7f);
            var dir = new Vector3(-0.55f, -0.10f, 0.83f) * (1f / (float)System.Math.Sqrt(0.55 * 0.55 + 0.01 + 0.83 * 0.83));
            var home = new Vector3(-0.02f, -0.06f, 0.08f);
            ArmedGrip.PalmAtLips(Grip, grip, Q(0.1f, 0.05f, 0f, 1f), home, dir, out var pos, out var rot);
            ArmedGrip.Mirror(Grip, grip, out var lp, out var lr);
            Near(pos + rot * lp, home);                    // the mirrored grip holds it exactly at home
            Near(rot * (lr * Vector3.forward), dir);       // and pointing out of the corner, not back into the mouth
        }
    }
}
