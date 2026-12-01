using System.Collections.Generic;
using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    public class CancelTakeTests
    {
        // smoker_start_pinch_goldencig and smoker_start_pinch as built 2026-11-30
        private static readonly List<KeyValuePair<float, int>> Golden = Lips(4.3f, 6.83f, 6.9f, 8.53f, 12.53f, 12.7f, 14.43f, 19.43f);
        private static readonly List<KeyValuePair<float, int>> Plain = Lips(4.3f, 10.53f);

        private static List<KeyValuePair<float, int>> Lips(params float[] times)
        {
            var list = new List<KeyValuePair<float, int>>();
            for (var i = 0; i < times.Length; i++)
            {
                list.Add(new KeyValuePair<float, int>(times[i], 1 - i % 2));
            }

            return list;
        }

        [Theory]
        [InlineData(5.5f, 8.53f)]       // the raid's cancel: not the 0.07 s brush at 6.83
        [InlineData(7f, 8.53f)]
        [InlineData(12.6f, 12.7f)]      // in the air of the reveal's toss: the catch
        [InlineData(15.25f, 19.43f)]    // the raid's other one
        public void GoldenTake(float t, float take) => Assert.Equal(take, CancelTake.Next(Golden, t));

        [Fact]
        public void PlainTake() => Assert.Equal(10.53f, CancelTake.Next(Plain, 4.47f));

        [Fact]
        public void NoTakeLeft() => Assert.Equal(float.MaxValue, CancelTake.Next(Plain, 11f));

        [Fact]
        public void OffsetStaysInTheClip()
        {
            Assert.Equal(19.01f / 20.33f, CancelTake.Offset(19.01f, 20.33f), 4);
            Assert.Equal(1f, CancelTake.Offset(21f, 20.33f));
            Assert.Equal(0f, CancelTake.Offset(-1f, 20.33f));
        }
    }
}
