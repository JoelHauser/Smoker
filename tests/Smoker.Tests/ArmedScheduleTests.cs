using System.Collections.Generic;
using System.Linq;
using System;
using Smoker.Client;
using Xunit;

public class ArmedScheduleTests
{
    /// <summary>Plays a five-minute armed smoke the way ArmedSmoke does: a gesture at each pause; a look when the plan has one due and
    /// nothing blocks it. blocked(t): a blocking stance at t.</summary>
    private static List<float> Looks(Random rng, float perFive, Func<float, bool> blocked, float seconds = 300f)
    {
        Func<float> roll = () => (float)rng.NextDouble();
        var s = new ArmedSchedule(roll, seconds);
        var plan = new InspectPlan(roll, perFive, 0f);
        var looks = new List<float>();
        var last = ArmedGesture.Auto;
        var t = s.First();
        for (var f = 0f; f < t; f += 0.5f)
        {
            if (blocked(f)) plan.Quiet(f, InspectPlan.AfterBlock);
        }

        while (seconds - t > ArmedSchedule.Room)
        {
            if (blocked(t)) plan.Quiet(t, InspectPlan.AfterBlock);
            ArmedGesture g;
            if (plan.Due(t) && !blocked(t))
            {
                g = ArmedGesture.Inspect;
                plan.Taken(t);
                looks.Add(t);
            }
            else
            {
                if (plan.Due(t) || (t >= plan.DueAt && blocked(t))) plan.PutOff(t);
                g = s.Pick(last);
            }

            last = g;
            var next = t + 5f + s.Pause();
            for (var f = t; f < next; f += 0.5f)
            {
                if (blocked(f)) plan.Quiet(f, InspectPlan.AfterBlock);
            }

            t = next;
        }

        return looks;
    }

    /// <summary>Joel 2026-12-04: roughly one to three looks in an uninterrupted five-minute smoke, varied, never close together.</summary>
    [Fact]
    public void AFiveMinuteSmokeHasOneToThreeLooks()
    {
        var rng = new Random(5);
        var counts = new int[6];
        for (var n = 0; n < 1000; n++)
        {
            var looks = Looks(rng, 2f, _ => false);
            counts[Math.Min(5, looks.Count)]++;
            for (var i = 0; i < looks.Count; i++)
            {
                Assert.True(looks[i] >= InspectPlan.FirstAfter, $"{looks[i]}");
                if (i > 0) Assert.True(looks[i] - looks[i - 1] >= InspectPlan.Cooldown, $"{looks[i] - looks[i - 1]}");
            }
        }

        Assert.True(counts[4] + counts[5] == 0, string.Join(",", counts));
        Assert.True(counts[1] + counts[2] + counts[3] >= 950, string.Join(",", counts));
        Assert.True(counts[1] > 50 && counts[2] > 300, "varied: " + string.Join(",", counts));
    }

    [Fact]
    public void NoLooksWhenTurnedOff() => Assert.Empty(Looks(new Random(1), 0f, _ => false));

    /// <summary>A long spell in patrol: no look in it, none made up for after it, none in the first seconds out of it.</summary>
    [Fact]
    public void ABlockedSpellIsNotMadeUpFor()
    {
        var rng = new Random(3);
        for (var n = 0; n < 500; n++)
        {
            var looks = Looks(rng, 2f, t => t >= 20f && t < 200f);
            Assert.DoesNotContain(looks, t => t >= 20f && t < 199.5f + InspectPlan.AfterBlock);   // (blocked sampled every 0.5 s here)
            Assert.True(looks.Count(t => t >= 200f) <= 1, string.Join(",", looks));
        }
    }

    [Fact]
    public void PlanQuietsAfterABlock()
    {
        var plan = new InspectPlan(() => 0f, 6f, 0f);
        Assert.True(plan.Due(plan.DueAt + 1f));
        plan.Quiet(plan.DueAt + 1f, InspectPlan.AfterBlock);
        Assert.False(plan.Due(plan.DueAt + 2f));
        Assert.True(plan.Due(plan.DueAt + 1f + InspectPlan.AfterBlock + 0.01f));
    }

    [Fact]
    public void AnInterruptedGestureComesBackSooner()
    {
        var s = new ArmedSchedule(() => 1f, 300f);
        Assert.True(s.AfterInterruption(false) < s.Pause());
        Assert.NotEqual(ArmedGesture.Inspect, s.Pick(ArmedGesture.Drag));
    }

    /// <summary>Joel 2026-12-05: no reach that only holds the cigarette at the lips; every drag takes it out for the exhale.</summary>
    [Fact]
    public void EveryDragTakesTheCigaretteOut()
    {
        var rng = new Random(3);
        var s = new ArmedSchedule(() => (float)rng.NextDouble(), 300f);
        foreach (var last in new[] { ArmedGesture.Auto, ArmedGesture.Drag, ArmedGesture.DragOut, ArmedGesture.Inspect, ArmedGesture.Ash })
        {
            for (var n = 0; n < 50; n++)
            {
                Assert.Equal(ArmedGesture.DragOut, s.Pick(last));
            }
        }
    }

    /// <summary>ArmedGrip.ElbowFor: both bones keep their lengths and the elbow bends toward the goal.</summary>
    [Theory]
    [InlineData(0.30f, 0.27f, 0.35f)]
    [InlineData(0.28f, 0.26f, 0.20f)]
    public void ThePredictedElbowKeepsTheBones(float upper, float fore, float reach)
    {
        var s = new UnityEngine.Vector3(0.1f, -0.2f, 0.05f);
        var dir = new UnityEngine.Vector3(-0.3f, 0.5f, 0.8f).normalized;
        var w = s + dir * reach;
        var goal = s + new UnityEngine.Vector3(0f, -1f, 0f);
        var e = ArmedGrip.ElbowFor(s, w, upper, fore, goal);
        Assert.InRange((e - s).magnitude, upper - 1e-4f, upper + 1e-4f);
        Assert.InRange((w - e).magnitude, fore - 1e-4f, fore + 1e-4f);
        Assert.True(UnityEngine.Vector3.Dot(e - s - dir * UnityEngine.Vector3.Dot(e - s, dir), goal - s) > 0f);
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
