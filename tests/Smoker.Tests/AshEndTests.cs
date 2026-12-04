using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    public class AshEndTests
    {
        /// <summary>The broken end of the ash closes to a point; its normals there must face out of the end (2026-12-04: they lay sideways or
        /// were nothing, and the end's middle drew as a black dot).</summary>
        [Theory]
        [InlineData(0.2f, 1.0f, 0f)]
        [InlineData(0.4f, 3.0f, 0f)]
        [InlineData(0.5f, 4.5f, 0.8f)]
        public void TheAshEndsMiddleFacesOut(float burnt, float length, float bend)
        {
            var m = CigaretteArt.BurnAsh(burnt, length, bend, 0.3f, 7, 2);
            var ring = CigaretteArt.TipSides + 1;
            var last = m.Count - ring;
            for (var k = last; k < m.Count; k++)
            {
                var nx = m.Normals[3 * k];
                var ny = m.Normals[3 * k + 1];
                var nz = m.Normals[3 * k + 2];
                var len = System.Math.Sqrt(nx * nx + ny * ny + nz * nz);
                Assert.True(len > 1e-6, $"vertex {k}: no normal");
                Assert.True(nz / len > 0.7, $"vertex {k}: ({nx}, {ny}, {nz}) doesn't face out of the end");
            }
        }
    }
}
