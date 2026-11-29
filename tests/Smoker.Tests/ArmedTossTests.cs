using Smoker.Client;
using UnityEngine;
using Xunit;

namespace Smoker.Tests
{
    public class ArmedTossTests
    {
        private static float Len(Vector3 v) => (float)System.Math.Sqrt(v.sqrMagnitude);

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void MovesSmoothlyFromTheLipsToTheRelease(int i)
        {
            var t = ArmedToss.All[i];
            t.At(0f, out var last, out var lastTurn);
            Assert.Equal(0f, Len(last), 5);
            Assert.Equal(1f, lastTurn.w, 5);
            for (var n = 1; n <= 500; n++)
            {
                var u = n / 500f;
                t.At(u, out var o, out var q);
                Assert.True(Len(o - last) / (t.Seconds / 500f) < 2.2f, $"{t.Name} too fast at {u}");
                Assert.True(o.x <= 1e-5f, $"{t.Name} goes toward the weapon at {u}");
                var dot = q.x * lastTurn.x + q.y * lastTurn.y + q.z * lastTurn.z + q.w * lastTurn.w;
                Assert.True(dot > 0.9999f, $"{t.Name} turns in a jump at {u}");
                last = o;
                lastTurn = q;
            }
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void TheHandRunsOnFromTheSpeedItLetsGoAt(int i)
        {
            var t = ArmedToss.All[i];
            const float dt = 0.002f;
            t.At(1f, out var end, out var endTurn);
            t.At(1f - dt / t.Seconds, out var before, out _);
            Assert.True(Len((end - before) / dt - t.PalmVelocity) < 0.06f, t.Name);
            t.After(0f, 0.045f, out var start, out var afterTurn);
            Assert.True(Len(start - end) < 1e-5f, t.Name);
            Assert.Equal(endTurn.w, afterTurn.w, 5);
            t.After(dt, 0.045f, out var next, out _);
            Assert.True(Len((next - start) / dt - t.PalmVelocity) < 0.08f, t.Name);
        }

        [Fact]
        public void TheyDifferInDirectionAndTime()
        {
            for (var i = 0; i < 3; i++)
            {
                for (var j = i + 1; j < 3; j++)
                {
                    var a = ArmedToss.All[i];
                    var b = ArmedToss.All[j];
                    Assert.True(Len(a.LaunchVelocity(Vector3.zero) - b.LaunchVelocity(Vector3.zero)) > 0.6f, $"{a.Name} / {b.Name}");
                    Assert.True(System.Math.Abs(a.Seconds - b.Seconds) > 0.05f, $"{a.Name} / {b.Name}");
                }
            }
        }
    }
}
