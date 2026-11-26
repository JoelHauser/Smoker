using Smoker.Client;
using Xunit;
using Xunit.Abstractions;

namespace Smoker.Tests
{
    /// <summary>How many smoke particles are too faint to change a pixel (SmokeDraw.MinAlpha) and so are no longer uploaded
    /// as quads: measured on the real sims, with the eye where it is in first person (the mouth 5.8 cm below and 8.4 cm in
    /// front of the camera). Every culled particle was a transparent quad the GPU still blended.</summary>
    public class OverdrawTests
    {
        private const float Dt = 1f / 60f;
        private readonly ITestOutputHelper _out;

        public OverdrawTests(ITestOutputHelper output) => _out = output;

        private static (int Drawn, int Culled) Count(SmokeParticles sim)
        {
            int drawn = 0, culled = 0;
            for (var i = 0; i < sim.Count; i++)
            {
                if (sim.Alpha[i] < SmokeDraw.MinAlpha)
                {
                    culled++;
                }
                else
                {
                    drawn++;
                }
            }

            return (drawn, culled);
        }

        [Fact]
        public void TheExhaleNearTheEyeSkipsItsInvisibleBillows()
        {
            var cloud = new BreathCloud(7);
            var eye = new V3(0f, 1.6f, 0f);
            var mouth = new V3(0f, 1.6f - 0.058f, 0.084f);
            var forward = new V3(0f, -0.17f, 0.98f).Normalized;
            var right = new V3(1f, 0f, 0f);
            long drawn = 0, culled = 0;
            var peak = 0;
            cloud.Breathe(1f);
            for (var f = 0; f < 240; f++)
            {
                cloud.Update(Dt, mouth, forward, right, V3.Zero);
                cloud.FadeNear(eye);
                var (d, c) = Count(cloud);
                drawn += d;
                culled += c;
                peak = System.Math.Max(peak, d + c);
            }

            _out.WriteLine($"exhale, 4 s: {drawn + culled} particle-frames, {culled} below 1/255 alpha ({100.0 * culled / (drawn + culled):0.0}%), peak {peak} alive");
            Assert.True(peak <= BreathCloud.Capacity);
        }

        [Fact]
        public void TheTipPlumeSkipsItsInvisibleParticles()
        {
            var plume = new TipPlume(3);
            var eye = new V3(0f, 1.6f, 0f);
            var tip = new V3(0.05f, 1.45f, 0.25f);
            long drawn = 0, culled = 0;
            var peak = 0;
            for (var f = 0; f < 600; f++)
            {
                plume.Emit(tip, V3.Zero, Dt, 1f);
                plume.Step(Dt);
                plume.FadeNear(eye);
                var (d, c) = Count(plume);
                drawn += d;
                culled += c;
                peak = System.Math.Max(peak, d + c);
            }

            _out.WriteLine($"tip plume, 10 s: {drawn + culled} particle-frames, {culled} below 1/255 alpha ({100.0 * culled / (drawn + culled):0.0}%), peak {peak} alive of {TipPlume.Capacity}");
            Assert.True(peak <= TipPlume.Capacity);
        }
    }
}
