using Smoker.Client;
using Xunit;

public class HumanEaseTests
{
    [Fact]
    public void EndsExactlyOnThePoses()
    {
        foreach (var f in new System.Func<float, float>[] { HumanEase.Reach, HumanEase.Leave, HumanEase.Smooth })
        {
            Assert.Equal(0f, f(0f), 5);
            Assert.Equal(1f, f(1f), 5);
            Assert.Equal(0f, HumanEase.Turn(f(0f), 0f), 5);
            Assert.Equal(1f, HumanEase.Turn(f(1f), 1f), 5);
        }
    }

    [Fact]
    public void NeverGoesBackAndPeaksWhereMeant()
    {
        float Peak(System.Func<float, float> f)
        {
            float best = 0f, at = 0f, prev = 0f, prevTurn = 0f;
            for (var i = 1; i <= 1000; i++)
            {
                var u = i / 1000f;
                var e = f(u);
                var turn = HumanEase.Turn(e, u);
                Assert.True(e >= prev - 1e-6f && turn >= prevTurn - 1e-6f);
                if (e - prev > best)
                {
                    best = e - prev;
                    at = u;
                }

                prev = e;
                prevTurn = turn;
            }

            return at;
        }

        Assert.InRange(Peak(HumanEase.Reach), 0.34f, 0.42f);
        Assert.InRange(Peak(HumanEase.Leave), 0.58f, 0.66f);
    }
}
