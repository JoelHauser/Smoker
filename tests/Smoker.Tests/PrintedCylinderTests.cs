using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    public class PrintedCylinderTests
    {
        /// <summary>Text printed on the paper or tipping must read the right way round (2026-12-13: a creator pack's printed
        /// name showed backwards). Unity is left-handed: looking at the print's face (+y) from outside with the lit end (+z) up,
        /// the viewer's right is +x, so u must grow toward +x there.</summary>
        [Fact]
        public void PrintReadsLeftToRightFromOutside()
        {
            var m = CigaretteArt.PrintedCylinder(0.004f, 0.05f);
            float? uLeft = null, uRight = null;
            for (var i = 0; i < m.Count; i++)
            {
                var p = m.At(i);
                if (p.Z < 0f || p.Y < 0.0039f)
                {
                    continue;                                    // the near end's ring, the +y face only (away from u's seam)
                }

                if (p.X < -0.0003f && p.X > -0.0008f)
                {
                    uLeft = m.Uvs[i * 2];
                }
                else if (p.X > 0.0003f && p.X < 0.0008f)
                {
                    uRight = m.Uvs[i * 2];
                }
            }

            Assert.NotNull(uLeft);
            Assert.NotNull(uRight);
            Assert.True(uRight > uLeft, $"u left {uLeft}, right {uRight}: the print would read mirrored");
        }

        /// <summary>The side a print is made to face (u 0.25, the tipping's mark) stays where it was: angle 90 degrees (+y).</summary>
        [Fact]
        public void TheMarksSideStaysPut()
        {
            var m = CigaretteArt.PrintedCylinder(0.004f, 0.05f);
            for (var i = 0; i < m.Count; i++)
            {
                var p = m.At(i);
                if (p.Y > 0.00399f)
                {
                    var u = ((m.Uvs[i * 2] % 1f) + 1f) % 1f;
                    Assert.Equal(0.25f, u, 3);
                }
            }
        }
    }
}
