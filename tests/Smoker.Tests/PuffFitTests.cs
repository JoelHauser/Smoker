using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    public class PuffFitTests
    {
        private static readonly float[][] Patterns =
        {
            new[] { 0.05f, 0.45f, 0.95f, 1.40f },
            new[] { 0.05f, 0.35f, 0.75f, 1.35f },
            new[] { 0.05f, 0.32f, 0.66f, 0.93f, 1.27f, 1.60f },
        };

        // the windows measured on the built clips (.work/lab/windows.py), clip seconds: ember to the armed handoff, to the take
        private static readonly float[] Windows = { 1.30f, 1.23f, 1.07f, 1.03f, 0.60f, 1.73f, 1.53f, 1.37f, 1.57f };

        [Fact]
        public void EveryLightUpGetsItsLastPuffOutAtEveryPace()
        {
            foreach (var p in Patterns)
            {
                foreach (var w in Windows)
                {
                    foreach (var pace in new[] { 0.6f, 0.9f, 1.2f, 1.5f })
                    {
                        var f = PuffFit.Fit(p, w / pace);
                        Assert.True(f.Length >= 2);
                        Assert.True(f[f.Length - 1] + PuffFit.BreathDelay <= w / pace + 0.001f, $"window {w / pace:0.00}: {string.Join(" ", f)}");
                        for (var i = 1; i < f.Length; i++)
                        {
                            Assert.True(f[i] > f[i - 1]);
                        }
                    }
                }
            }
        }

        [Fact]
        public void RoomEnoughLeavesThePatternAlone()
        {
            foreach (var p in Patterns)
            {
                Assert.Equal(p, PuffFit.Fit(p, 3f));
            }
        }

        [Fact]
        public void DrawsAreDroppedRatherThanHurried()
        {
            Assert.Equal(2, PuffFit.Fit(Patterns[2], 0.67f).Length);
            Assert.Equal(6, PuffFit.Fit(Patterns[2], 1.5f).Length);
        }
    }
}
