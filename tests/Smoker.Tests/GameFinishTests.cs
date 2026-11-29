using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    public class GameFinishTests
    {
        [Fact]
        public void PaperIsAsMatteAsTheMatchbox() => Assert.InRange(GameFinish.Alpha(0.14f, 0f), 0.02f, 0.06f);

        [Fact]
        public void AFoilBandShinesMoreThanPaper() => Assert.True(GameFinish.Alpha(0.45f, 0.6f) > 3f * GameFinish.Alpha(0.14f, 0f));

        [Fact]
        public void NeverGlossierThanTheMatchboxGets()
        {
            foreach (var g in new[] { -1f, 0f, 0.5f, 1f, 2f })
            {
                foreach (var m in new[] { -1f, 0f, 1f, 2f })
                {
                    Assert.InRange(GameFinish.Alpha(g, m), 0.02f, 0.47f);
                }
            }
        }
    }
}
