using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>Our clips take the snack controller's first-person states by the game clips' names.</summary>
    public class ClipRolesTests
    {
        [Theory]
        [InlineData("item_food_snacker_beef_start", "LightUp")]
        [InlineData("item_food_snacker_beef_use_1", "Smoking")]
        [InlineData("item_food_snacker_beef_use_2", "Discard")]
        [InlineData("item_food_snacker_beef_abort_1", "Lowered")]
        [InlineData("item_food_snacker_beef_abort_2", "Released")]
        [InlineData("item_food_snacker_beef_abort_3", "Empty")]
        [InlineData("item_food_snacker_beef_start_3rd", "None")]
        [InlineData("item_food_snacker_beef_idle", "None")]
        [InlineData("hands_idle_start", "None")]
        [InlineData("", "None")]
        [InlineData(null, "None")]
        public void ByName(string clip, string role) => Assert.Equal(role, ClipRoles.RoleOf(clip).ToString());
    }
}
