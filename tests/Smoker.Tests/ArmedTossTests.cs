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
            // the wrist runs on too, from the speed it turns at, and settles within a comfortable way
            t.After(dt, 0.045f, out _, out var turned);
            var dot = System.Math.Min(1.0, System.Math.Abs(turned.x * endTurn.x + turned.y * endTurn.y + turned.z * endTurn.z + turned.w * endTurn.w));
            Assert.InRange(2.0 * System.Math.Acos(dot) * 57.29578 / dt, Len(t.TurnRate) * 0.7, Len(t.TurnRate) * 1.2);
            t.After(1f, 0.045f, out _, out var last);
            dot = System.Math.Min(1.0, System.Math.Abs(last.x * endTurn.x + last.y * endTurn.y + last.z * endTurn.z + last.w * endTurn.w));
            Assert.True(2.0 * System.Math.Acos(dot) * 57.29578 < 35.0, t.Name);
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
                    for (var g = 0; g < 3; g++)
                    {
                        Assert.True(Len(a.LaunchVelocity(Vector3.zero, g) - b.LaunchVelocity(Vector3.zero, g)) > 0.5f, $"{a.Name} / {b.Name}, grip {g}");
                    }

                    Assert.True(System.Math.Abs(a.Seconds - b.Seconds) > 0.05f, $"{a.Name} / {b.Name}");
                }
            }
        }
    }
}
