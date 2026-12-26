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

            var once = kind is SmokeSound.CapOpen or SmokeSound.CapClose or SmokeSound.PackOpen or SmokeSound.BoxRest or SmokeSound.Spit or SmokeSound.Toast;     // (one take picked)
            Assert.True(n >= (once ? 1 : 2), $"{kind}: {n}");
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
