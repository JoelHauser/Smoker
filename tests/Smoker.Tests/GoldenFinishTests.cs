using System;
using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The golden cigarette's finish (brief point 6): the SPT stamp is engraved in the paper's own maps (no decal),
    /// cut in where the letters are and flat elsewhere, and the normal map is packed the way EFT's are (DXT5nm).</summary>
    public class GoldenFinishTests
    {
        private static int Texel(float alongMm, float roundMm)
        {
            var v = alongMm / 49f;
            // the paper maps u = 0.5 - angle (PrintedCylinder): the stamp's texture u, its round axis reversed
            var u = 0.5f - CigaretteArt.GoldStampU - roundMm / (2f * (float)Math.PI * 3.9f);
            u -= (float)Math.Floor(u);
            var x = Math.Min(CigaretteArt.GoldW - 1, (int)(u * CigaretteArt.GoldW));
            var y = Math.Min(CigaretteArt.GoldH - 1, (int)(v * CigaretteArt.GoldH));
            return y * CigaretteArt.GoldW + x;
        }

        [Fact]
        public void StampIsCutInAndTheRestIsFlat()
        {
            var s = CigaretteArt.Gold();
            var cut = 0;
            var deepest = 0f;
            // the stamp's box: some texels cut to the full depth (the letters' floors)
            for (var a = -3f; a <= 3f; a += 0.05f)
            {
                for (var r = -1.5f; r <= 1.5f; r += 0.05f)
                {
                    var h = s.Height[Texel(CigaretteArt.StampCentreMm + a, r)];
                    deepest = Math.Min(deepest, h);
                    if (h < -0.03f)
                    {
                        cut++;
                    }
                }
            }

            Assert.True(deepest < -0.03f, $"deepest cut {deepest} mm");
            Assert.True(cut > 300, $"{cut} texels cut to the floor");
            // past the stamp (it ends 16.3 mm along) and the rings: only the brushed grain (about a micrometre)
            for (var a = 19f; a < 45f; a += 1.7f)
            {
                for (var r = -12f; r < 12f; r += 1.3f)
                {
                    var i = Texel(a, r);
                    Assert.True(Math.Abs(s.Height[i]) < 0.002f, $"height {s.Height[i]} mm at {a} mm");
                    Assert.Equal(0f, s.Recess[i]);
                }
            }
        }

        [Fact]
        public void NormalMapIsDxt5nmAndTiltsOnlyAtTheEngraving()
        {
            var n = CigaretteArt.GoldPaperNormal();
            Assert.Equal(CigaretteArt.GoldW, n.Width);
            Assert.Equal(CigaretteArt.GoldH, n.Height);
            var maxTilt = 0;
            for (var i = 0; i < n.Width * n.Height; i += 97)
            {
                Assert.Equal(255, n.Rgba[i * 4]);                 // red unused (1), as the game's normal maps
                Assert.Equal(n.Rgba[i * 4 + 1], n.Rgba[i * 4 + 2]);
            }

            var flat = Texel(30f, 6f);
            Assert.InRange(n.Rgba[flat * 4 + 1], 118, 138);         // y ~ 0
            Assert.InRange(n.Rgba[flat * 4 + 3], 118, 138);         // x ~ 0 (alpha)
            for (var a = -3f; a <= 3f; a += 0.02f)
            {
                var i = Texel(CigaretteArt.StampCentreMm + a, 0.3f);
                maxTilt = Math.Max(maxTilt, Math.Max(Math.Abs(n.Rgba[i * 4 + 1] - 128), Math.Abs(n.Rgba[i * 4 + 3] - 128)));
            }

            Assert.True(maxTilt > 40, $"the letters' walls tilt the normal by only {maxTilt}/127");
        }

        [Fact]
        public void GamePaperIsDullerInTheCuts()
        {
            var s = CigaretteArt.Gold();
            var img = CigaretteArt.GoldPaper(true);
            float field = 0f, floor = 0f;
            int nf = 0, nr = 0;
            for (var i = 0; i < s.Recess.Length; i += 13)
            {
                var gloss = img.Rgba[i * 4 + 3] / 255f;
                if (s.Recess[i] > 0.99f)
                {
                    floor += gloss;
                    nr++;
                }
                else if (s.Height[i] > -0.002f && s.Rim[i] == 0f)
                {
                    field += gloss;
                    nf++;
                }
            }

            Assert.True(nr > 0 && nf > 0);
            field /= nf;
            floor /= nr;
            Assert.InRange(field, 0.36f, 0.48f);                    // the Gold Zibbo's polish, ~0.39
            Assert.True(floor < field * 0.4f, $"cut floors gloss {floor:0.00} vs field {field:0.00}");
        }
    }
}
