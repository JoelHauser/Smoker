using System;
using System.Linq;
using Smoker.Client;
using Xunit;

public class SoundTests
{
    [Fact]
    public void EverySoundShipsAndReads()
    {
        foreach (SmokeSound kind in Enum.GetValues(typeof(SmokeSound)))
        {
            var n = 0;
            for (var i = 1; i <= 8; i++)
            {
                var b = Sounds.Resource(kind, i);
                if (b == null)
                {
                    break;
                }

                n++;
                var data = Wav.Read(b, out var rate);
                Assert.True(rate == 32000 || rate == 44100);
                Assert.InRange(data.Length / (float)rate, 0.04f, 2.6f);
                var peak = data.Max(Math.Abs);
                Assert.InRange(peak, 0.02f, 0.95f);
                // no click at either end
                Assert.True(Math.Abs(data[0]) < 0.02f && Math.Abs(data[^1]) < 0.02f, $"{kind}_{i}");
            }

            Assert.True(n >= (kind == SmokeSound.CapOpen || kind == SmokeSound.CapClose ? 1 : 2), $"{kind}: {n}");
            Assert.InRange(Sounds.Of(kind).Level, 0.04f, 0.4f);
            Assert.InRange(Sounds.Of(kind).Range, 1f, 12f);
        }

        Assert.True(Sounds.Of(SmokeSound.Draw).Range <= 3f && Sounds.Of(SmokeSound.Exhale).Range <= 4f);
    }

    [Fact]
    public void NeverTheSameTakeTwiceRunning()
    {
        var rng = new Random(5);
        var p = new SoundPick(() => (float)rng.NextDouble());
        var last = -1;
        var seen = new int[3];
        for (var i = 0; i < 600; i++)
        {
            var k = p.Next(1, 3);
            Assert.InRange(k, 0, 2);
            Assert.NotEqual(last, k);
            seen[last = k]++;
        }

        Assert.All(seen, n => Assert.InRange(n, 120, 280));
    }

    [Fact]
    public void GarbageIsRefused() => Assert.ThrowsAny<Exception>(() => Wav.Read(new byte[100], out _));
}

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

public class WearTests
{
    [Fact]
    public void SameCigaretteSameWear()
    {
        Assert.Equal(CigaretteArt.WearSeed("abc:7"), CigaretteArt.WearSeed("abc:7"));
        var seen = Enumerable.Range(1, 20).Select(i => CigaretteArt.WearSeed("65f0c1d2e3:" + i) % CigaretteArt.WearVariants).Distinct().Count();
        Assert.True(seen >= 5, $"{seen} different in a pack of 20");
    }

    [Fact]
    public void RestrainedAndDifferent()
    {
        for (var v = 0; v < CigaretteArt.WearVariants; v++)
        {
            var w = CigaretteArt.Wear(v, false);
            Assert.InRange(w.R.Average(), 0.95f, 1.02f);
            Assert.True(w.B.Min() > 0.70f, $"{v}: {w.B.Min()}");
            Assert.True(w.Relief.Max() - w.Relief.Min() < 0.35f);
            Assert.All(w.Relief, x => Assert.False(float.IsNaN(x)));
            // no seam where the paper meets round the back
            for (var y = 0; y < w.Height; y += 37)
            {
                Assert.InRange(Math.Abs(w.Relief[y * w.Width] - w.Relief[y * w.Width + w.Width - 1]), 0f, 0.03f);
            }
        }

        var a = CigaretteArt.Wear(0, false);
        var b = CigaretteArt.Wear(7, false);
        Assert.True(a.R.Zip(b.R, (x, y) => Math.Abs(x - y)).Average() > 0.004f);
    }

    [Fact]
    public void LayingWearKeepsAlphaAndTheSource()
    {
        var paper = CigaretteArt.PaperFor(Brand.Malboro);
        var copy = (byte[])paper.Rgba.Clone();
        CigaretteArt.LayWear(copy, paper.Width, paper.Height, CigaretteArt.Wear(7, false));
        Assert.NotEqual(paper.Rgba, copy);
        for (var i = 3; i < copy.Length; i += 4)
        {
            Assert.Equal(paper.Rgba[i], copy[i]);
        }
    }
}

public class StanceTests
{
    [Fact]
    public void OnlyCleanStancesShowTheCigarette()
    {
        foreach (var s in new[] { "None", "LowReady", "PatrolStance" }) Assert.True(StanceMod.ShowsCigarette(s), s);
        foreach (var s in new[] { "HighReady", "ShortStock", "ActiveAiming", "LeftShoulder", "PistolCompress", "Mounting", "Aiming", "Melee" })
            Assert.False(StanceMod.ShowsCigarette(s), s);
    }

    /// <summary>No pitched voice in the breaths (the first exhales came from a sigh: periodicity 0.91).</summary>
    [Fact]
    public void BreathsHaveNoVoice()
    {
        foreach (var kind in new[] { SmokeSound.Draw, SmokeSound.Exhale })
        {
            for (var i = 1; Sounds.Resource(kind, i) is byte[] b; i++)
            {
                var x = Wav.Read(b, out var rate);
                var n = rate / 5;
                var lp = new float[x.Length];
                float y = 0f, z = 0f;
                for (var k = 0; k < x.Length; k++) { y += (x[k] - y) * 0.16f; z += (y - z) * 0.16f; lp[k] = z; }
                for (var at = rate / 4; at + 2 * n < x.Length; at += n / 2)
                {
                    double e = 0, best = 0;
                    for (var k = 0; k < n; k++) e += lp[at + k] * lp[at + k];
                    for (var lag = rate / 300; lag < rate / 85; lag++)
                    {
                        double c = 0, e2 = 0;
                        for (var k = 0; k < n; k++) { c += lp[at + k] * lp[at + k + lag]; e2 += lp[at + k + lag] * lp[at + k + lag]; }
                        best = System.Math.Max(best, c / System.Math.Sqrt(e * e2 + 1e-12));
                    }

                    Assert.True(best < 0.75, $"{kind}_{i} at {at / (float)rate:0.00}: {best:0.00}");
                }
            }
        }
    }
}
