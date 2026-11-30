using System;
using System.Linq;
using Smoker.Client;
using Xunit;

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
