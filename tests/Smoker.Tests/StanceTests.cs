using System.Linq;
using Smoker.Client;
using Xunit;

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
