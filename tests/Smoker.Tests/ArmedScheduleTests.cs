using System;
using Smoker.Client;
using Xunit;

public class ArmedScheduleTests
{
    /// <summary>A 33 s cigarette left alone is always looked at once, and never only looked at.</summary>
    [Theory]
    [InlineData(33f, 1.0)]
    [InlineData(20f, 1.0)]
    [InlineData(60f, 1.0)]
    public void EveryCigaretteIsLookedAt(float seconds, double share)
    {
        var rng = new Random(9);
        var looked = 0;
        var gestures = 0;
        for (var n = 0; n < 500; n++)
        {
            var s = new ArmedSchedule(() => (float)rng.NextDouble());
            var t = s.First();
            var last = ArmedGesture.Auto;
            var inspected = false;
            while (seconds - t > ArmedSchedule.Room)
            {
                var g = s.Pick(last, inspected);
                Assert.True(!(g == ArmedGesture.Inspect && last == ArmedGesture.Inspect));
                inspected |= g == ArmedGesture.Inspect;
                last = g;
                gestures++;
                t += 5f + s.Pause();
            }

            looked += inspected ? 1 : 0;
        }

        Assert.True(looked >= 500 * share, $"{looked}");
        Assert.True(gestures / 500f < seconds / 10f, "occasional, not constant");
    }

    /// <summary>The five-minute default: about ten gestures, looked at early, and at most a few more looks, a minute and more apart.</summary>
    [Fact]
    public void AFiveMinuteSmokeIsPacedLikeACigarette()
    {
        var rng = new Random(5);
        for (var n = 0; n < 300; n++)
        {
            var s = new ArmedSchedule(() => (float)rng.NextDouble(), 300f);
            var t = s.First();
            var last = ArmedGesture.Auto;
            var inspected = false;
            var lookedAt = float.NegativeInfinity;
            int gestures = 0, looks = 0;
            while (300f - t > ArmedSchedule.Room)
            {
                var g = s.Pick(last, inspected, inspected ? t - lookedAt : float.PositiveInfinity);
                if (g == ArmedGesture.Inspect)
                {
                    Assert.True(!inspected || t - lookedAt >= ArmedSchedule.LookAgainAfter);
                    lookedAt = t;
                    looks++;
                }

                inspected |= g == ArmedGesture.Inspect;
                last = g;
                gestures++;
                t += 5f + s.Pause();
            }

            Assert.InRange(gestures, 7, 14);
            Assert.InRange(looks, 1, 4);
        }
    }

    [Fact]
    public void AnInterruptedLookComesBackSoon()
    {
        var s = new ArmedSchedule(() => 1f);
        Assert.True(s.AfterInterruption(false) <= 6f);
        Assert.Equal(ArmedGesture.Inspect, s.Pick(ArmedGesture.Inspect, false));
    }

    /// <summary>The squash leaves a constant view-axis offset between the arm's pivot and the camera's: steering to
    /// "wanted minus measured" lands on the cigarette whatever the pivots are (ArmedSmoke.MeasureError).</summary>
    [Theory]
    [InlineData(0.79f, 0.025f)]
    [InlineData(0.65f, -0.04f)]
    [InlineData(1f, 0.03f)]
    public void TheMeasuredOffsetIsTakenOff(float k, float pivots)
    {
        var axis = new UnityEngine.Vector3(0.1f, -0.2f, 0.97f);
        axis /= (float)Math.Sqrt(UnityEngine.Vector3.Dot(axis, axis));
        var want = new UnityEngine.Vector3(-0.05f, -0.06f, 0.11f);
        var error = new UnityEngine.Vector3(0f, 0f, 0f);
        UnityEngine.Vector3 drawn = default;
        for (var i = 0; i < 12; i++)
        {
            var steered = ArmedGrip.Unsquash(want - error, axis, k);
            drawn = ArmedGrip.Squash(steered, axis, k) + axis * ((1f - k) * pivots);
            error += (drawn - ArmedGrip.Squash(steered, axis, k) - error) * 0.5f;
        }

        Assert.True((drawn - want).sqrMagnitude < 1e-8f, $"{(drawn - want).sqrMagnitude}");
    }
}
