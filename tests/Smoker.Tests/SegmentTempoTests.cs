using Smoker.Client;
using Xunit;

public class SegmentTempoTests
{
    [Fact]
    public void OnlyDragsAndIdlesVary()
    {
        Assert.Equal(1f, SegmentTempo.Pick(0.0f, false));
        Assert.Equal(1f, SegmentTempo.Pick(0.99f, false));
    }

    [Fact]
    public void StaysWithinBounds()
    {
        for (var r = 0f; r < 1f; r += 0.01f)
        {
            var t = SegmentTempo.Pick(r, true, 1.03f, 1.02f);
            Assert.InRange(t, SegmentTempo.Min, SegmentTempo.Max);
        }
    }

    [Fact]
    public void NotTheSameSideThreeTimesRunning()
    {
        Assert.True(SegmentTempo.Pick(0.9f, true, 1.03f, 1.02f) < 1f);
        Assert.True(SegmentTempo.Pick(0.1f, true, 0.97f, 0.96f) > 1f);
        Assert.True(SegmentTempo.Pick(0.9f, true, 1.03f, 0.98f) > 1f);      // the two before differ: as rolled
    }
}
