using System;
using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>SmokeSim (the tip plume and the breath): stays finite and bounded, starts at the source, rises, and
    /// smoke already out never follows the hand.</summary>
    public class SmokeTests
    {
        private const float Dt = 1f / 60f;

        [Fact]
        public void TipPlumeRisesAndIgnoresTheHandOnceOut()
        {
            var a = new TipPlume(1);
            var b = new TipPlume(1);
            var tip = new V3(0f, 0f, 0.3f);
            for (var f = 0; f < 120; f++)
            {
                a.Emit(tip, V3.Zero, Dt, 1f);
                b.Emit(tip, V3.Zero, Dt, 1f);
                a.Step(Dt);
                b.Step(Dt);
            }

            // b's hand jerks away 20 cm and stops feeding; a stops feeding where it is
            b.Emit(tip + new V3(0.2f, 0f, 0f), new V3(12f, 0f, 0f), Dt, 0f);
            for (var f = 0; f < 60; f++)
            {
                a.Step(Dt);
                b.Step(Dt);
            }

            Assert.Equal(a.Count, b.Count);
            var top = -1f;
            for (var i = 0; i < a.Count; i++)
            {
                Assert.True(a.Pos[i].Finite && a.Size[i] > 0f && a.Alpha[i] >= 0f && a.Alpha[i] <= 1f);
                Assert.True((a.Pos[i] - b.Pos[i]).Length < 1e-5f, "smoke already out moved with the hand");
                top = Math.Max(top, a.Pos[i].Y);
            }

            Assert.InRange(top, 0.1f, 0.6f);
        }

        [Fact]
        public void TipPlumeStartsAtTheTip()
        {
            var p = new TipPlume(2);
            var tip = new V3(0.1f, -0.2f, 0.3f);
            p.Emit(tip, V3.Zero, Dt, 1f);
            p.Emit(tip, V3.Zero, Dt, 1f);
            Assert.True(p.Count > 0);
            for (var i = 0; i < p.Count; i++)
            {
                Assert.True((p.Pos[i] - tip).Length < 0.002f);
            }
        }

        [Theory]
        [InlineData(1f)]
        [InlineData(0.3f)]
        public void BreathTravelsSlowsAndThins(float strength)
        {
            var c = new BreathCloud(3);
            var mouth = new V3(0f, -0.058f, 0.104f);
            var fwd = new V3(0f, -0.17f, 0.98f).Normalized;
            c.Breathe(strength);
            var far = 0f;
            var maxAlpha = 0f;
            for (var f = 0; f < 270; f++)
            {
                c.Update(Dt, mouth, fwd, new V3(1f, 0f, 0f), V3.Zero);
                for (var i = 0; i < c.Count; i++)
                {
                    Assert.True(c.Pos[i].Finite && c.Alpha[i] >= 0f && c.Alpha[i] <= 1f);
                    far = Math.Max(far, c.Pos[i].Z - mouth.Z);
                    if (f > 150)
                    {
                        maxAlpha = Math.Max(maxAlpha, c.Alpha[i]);
                    }
                }
            }

            // reaches a hand-span or two, not metres; by 2.5 s it is faint
            Assert.InRange(far, 0.08f, 0.8f);
            Assert.True(maxAlpha < 0.25f, $"still dense after 2.5 s: {maxAlpha}");
        }
    }
}
