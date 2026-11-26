using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>The golden cigarette's roll: the same answer for the same pack and count every time (every Fika client
    /// must agree), close to 1 in 100 over many cigarettes, and not tied to a pack (each cigarette is its own roll).</summary>
    public class GoldenTests
    {
        [Fact]
        public void SameInputSameAnswer()
        {
            for (var i = 0; i < 200; i++)
            {
                var id = "6745a1b2c3d4e5f60718" + i.ToString("D4");
                Assert.Equal(Ignition.GoldenRoll(id, 20000), Ignition.GoldenRoll(id, 20000));
            }
        }

        [Fact]
        public void AboutOneInAHundred()
        {
            var golden = 0;
            const int packs = 5000, perPack = 20;
            for (var p = 0; p < packs; p++)
            {
                var id = "6745a1b2c3d4e5f6" + p.ToString("x8");
                for (var left = perPack; left >= 1; left--)
                {
                    if (Ignition.GoldenRoll(id, left * 1000))
                    {
                        golden++;
                    }
                }
            }

            var rate = golden / (double)(packs * perPack);
            Assert.InRange(rate, 0.008, 0.012);
        }
    }
}
