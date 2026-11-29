using System;
using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    public class BurnPaceTests
    {
        private const float Max = 0.64f;

        /// <summary>A smoke of `seconds` at `fps`: burnt at each share of it. Draws as SmokeEvents makes them: while lighting, then 1.6 s every 6 s.</summary>
        private static float[] Smoke(float seconds, int fps, bool draws = true)
        {
            var at = new float[11];
            float burnt = 0f, dt = 1f / fps;
            var n = (int)Math.Round(seconds * fps);
            var mark = 1;
            for (var i = 1; i <= n; i++)
            {
                var t = i * dt;
                var drawing = draws && (t < 0.4f || t > 0.95f && t < 1.4f || t % 6f < 1.6f);
                var next = BurnPace.Next(burnt, Max, dt, drawing, t, Math.Max(seconds - t, 1e-4f));
                Assert.True(next >= burnt && next <= Max);
                burnt = next;
                if (mark <= 10 && i >= n * mark / 10)
                {
                    at[mark++] = burnt;
                }
            }

            return at;
        }

        [Theory]
        [InlineData(8f, 60)]
        [InlineData(14f, 60)]
        [InlineData(30f, 60)]
        [InlineData(60f, 144)]
        [InlineData(180f, 30)]
        public void TheSameShareOfTheSmokeLeavesTheSameLength(float seconds, int fps)
        {
            var at = Smoke(seconds, fps);
            for (var i = 1; i < 10; i++)
            {
                Assert.InRange(at[i], Max * i / 10f - BurnPace.Band - 0.005f, Max * i / 10f + BurnPace.Band + 0.005f);
            }

            Assert.InRange(at[10], Max - 0.005f, Max);
        }

        [Fact]
        public void ADrawVisiblyEatsTheCigarette()
        {
            float Rate(bool drawing) => BurnPace.Next(0.32f, Max, 0.02f, drawing, 15f, 15f) - 0.32f;
            Assert.True(Rate(true) > 5f * Rate(false));
        }

        [Fact]
        public void NothingBurnsWithNoTimeOrNoFrame()
        {
            Assert.Equal(0.2f, BurnPace.Next(0.2f, Max, 0.02f, true, 5f, 0f));
            Assert.Equal(0.2f, BurnPace.Next(0.2f, Max, 0f, true, 5f, 5f));
        }
    }
}
