using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>What typed into the flea market search brings up every smokable pack (Joel: "just cigs / cigarette").</summary>
    public class FleaSearchTests
    {
        [Theory]
        [InlineData("cig")]
        [InlineData("cigs")]
        [InlineData("CIGS")]
        [InlineData(" cigarette ")]
        [InlineData("cigarettes")]
        [InlineData("ciga")]
        public void FindsThePacks(string typed) => Assert.True(FleaSearch.AsksForCigarettes(typed));

        [Theory]
        [InlineData("ci")]                 // the game searches from 3 characters
        [InlineData("cigar")] // (on the way to "cigarette": counts)
        [InlineData("smokes")]
        [InlineData("cigsx")]
        [InlineData("tobacco")]
        [InlineData(null)]
        public void LeavesOtherSearchesAlone(string typed)
        {
            var expected = typed == "cigar";
            Assert.Equal(expected, FleaSearch.AsksForCigarettes(typed));
        }
    }
}
