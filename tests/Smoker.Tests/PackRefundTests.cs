using System;
using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>A use cut short while the cigarette is still in the pack puts it back: what the game's residue then floors (MedEffect.Residue
    /// floors the resource, finished or interrupted) leaves the pack its count. Out of the pack, or finished, the use costs it as before.</summary>
    public class PackRefundTests
    {
        // the game's own end of a use: the resource floored
        private static float Residue(float now, float start, bool interrupted, bool inPack) =>
            (float)Math.Floor(PackRefund.Kept(now, start, interrupted, inPack));

        [Theory]
        [InlineData(20f, 0.001f)]
        [InlineData(20f, 0.3f)]
        [InlineData(1f, 0.2f)]          // the last one: the pack isn't emptied (and so not removed) by a put-back
        [InlineData(7f, 0.999f)]        // the whole drain done, still in the pack
        public void PutBackKeepsTheCigarette(float start, float drained)
        {
            var left = Residue(start - drained, start, true, true);
            Assert.Equal(start, left);
            Assert.Equal(PackFill.Left(start), PackFill.Left(left));
        }

        [Theory]
        [InlineData(20f, 0.3f, true, false)]    // cancelled after it left the pack: thrown away, gone
        [InlineData(20f, 0.999f, false, false)] // smoked
        [InlineData(20f, 0.999f, false, true)]  // (a finished use is never refunded, whatever the flag says)
        public void OtherwiseItIsUsed(float start, float drained, bool interrupted, bool inPack) =>
            Assert.Equal(start - 1f, Residue(start - drained, start, interrupted, inPack));

        [Fact]
        public void NeverTakesFromThePack() =>
            Assert.Equal(5f, PackRefund.Kept(5f, 4f, true, true));
    }
}
