using System.Collections.Generic;
using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    public class SmokeStartTests
    {
        private static PackChoice.Candidate P(string id, bool pockets, float left, string template = "t") =>
            new PackChoice.Candidate { Id = id, Template = template, Place = pockets ? 0 : 1, Left = left };

        [Fact]
        public void TheLastPackUsedWhileItIsThere()
        {
            var packs = new List<PackChoice.Candidate> { P("a", true, 3), P("b", false, 20) };
            Assert.Equal(1, PackChoice.Pick(packs, "b"));
            Assert.Equal(0, PackChoice.Pick(packs, "gone"));
            Assert.Equal(0, PackChoice.Pick(packs, null));
            // used up: the order decides again
            packs[1] = P("b", false, 0);
            Assert.Equal(0, PackChoice.Pick(packs, "b"));
        }

        [Fact]
        public void PocketsThenTheOpenedPackThenAFixedOrder()
        {
            Assert.Equal(1, PackChoice.Pick(new List<PackChoice.Candidate> { P("a", false, 1), P("b", true, 20) }, null));
            Assert.Equal(1, PackChoice.Pick(new List<PackChoice.Candidate> { P("a", true, 20), P("b", true, 4) }, null));
            Assert.Equal(1, PackChoice.Pick(new List<PackChoice.Candidate> { P("a", true, 20, "y"), P("b", true, 20, "x") }, null));
            // whatever order they are found in
            Assert.Equal(1, PackChoice.Pick(new List<PackChoice.Candidate> { P("b", true, 20), P("a", true, 20) }, null));
            Assert.Equal(0, PackChoice.Pick(new List<PackChoice.Candidate> { P("a", true, 20), P("b", true, 20) }, null));
        }

        [Fact]
        public void TheBackpackComesLast()
        {
            var bag = new PackChoice.Candidate { Id = "a", Template = "t", Place = 2, Left = 1 };
            Assert.Equal(1, PackChoice.Pick(new List<PackChoice.Candidate> { bag, P("b", false, 20) }, null));
            Assert.Equal(0, PackChoice.Pick(new List<PackChoice.Candidate> { bag, P("b", false, 20) }, "a"));
            Assert.Equal(0, PackChoice.Pick(new List<PackChoice.Candidate> { bag }, null));
        }

        [Fact]
        public void NoPackOrOnlyEmptyOnes()
        {
            Assert.Equal(-1, PackChoice.Pick(new List<PackChoice.Candidate>(), "a"));
            Assert.Equal(-1, PackChoice.Pick(new List<PackChoice.Candidate> { P("a", true, 0) }, "a"));
        }

        private static MouthRules.Piece Shield(bool down, bool jaw) => new MouthRules.Piece { Template = "s", Attachment = true, Shield = true, Down = down, Jaw = jaw };
        private static MouthRules.Piece Face(string id) => new MouthRules.Piece { Template = id, FaceSlot = true, Down = true };

        [Fact]
        public void ShieldsByTheirStateAndReach()
        {
            Assert.True(MouthRules.Covers(Shield(true, true)));
            Assert.False(MouthRules.Covers(Shield(false, true)));      // raised
            Assert.False(MouthRules.Covers(Shield(true, false)));      // half visor, down
            Assert.False(MouthRules.Covers(Shield(false, false)));
        }

        [Fact]
        public void FaceItems()
        {
            Assert.False(MouthRules.Covers(Face("572b7f1624597762ae139822")));     // balaclava with a mouth hole
            Assert.False(MouthRules.Covers(Face("67a9e9f09de6826a650ee074")));     // balaclava without one: cloth
            Assert.True(MouthRules.Covers(Face("572b7fa524597762b747ce82")));      // half-mask
            Assert.True(MouthRules.Covers(Face("5b4326435acfc433000ed01d")));      // neoprene mask
            Assert.False(MouthRules.Covers(Face("5ab8f85d86f7745cd93a1cf5")));     // shemagh
            Assert.True(MouthRules.Covers(Face("5b432b2f5acfc4771e1c6622")));      // Shattered armored mask
            Assert.True(MouthRules.Covers(Face("5b432c305acfc40019478128")));      // GP-5 gas mask
            Assert.True(MouthRules.Covers(Face("5bd071d786f7747e707b93a3")));      // Jason mask
            Assert.True(MouthRules.Covers(Face("62a61bbf8ec41a51b34758d2")));      // Big Pipe's pipe: in the mouth
            Assert.False(MouthRules.Covers(Face("5bd073a586f7747e6f135799")));     // mustache
            Assert.True(MouthRules.Covers(Face("modded")));                        // unknown: covered
            // a welding mask: a shield with no hinge, the jaw protected
            Assert.True(MouthRules.Covers(new MouthRules.Piece { Template = "60a7ad2a2198820d95707a2e", FaceSlot = true, Shield = true, Down = true, Jaw = true }));
        }

        [Fact]
        public void HelmetsAndWhatIsMountedOnThem()
        {
            Assert.False(MouthRules.Covers(new MouthRules.Piece { Template = "helmet", Down = true, Jaw = true }));     // a helmet itself: chin straps
            Assert.True(MouthRules.Covers(new MouthRules.Piece { Template = "mandible", Attachment = true, Down = true, Jaw = true }));
            Assert.False(MouthRules.Covers(new MouthRules.Piece { Template = "ears", Attachment = true, Down = true }));
            Assert.False(MouthRules.Covers(new MouthRules.Piece { Template = "5c178a942e22164bef5ceca3", Attachment = true, Down = true, Jaw = true }));   // chops
            Assert.True(MouthRules.Covers(new MouthRules.Piece { Template = "66bdc28a0b603c26902b2011", Down = true }));                                  // Ronin
        }

        [Fact]
        public void YourOwnListsComeFirst()
        {
            var mine = MouthRules.Ids(" modded, 572b7f1624597762ae139822;s ");
            Assert.Equal(3, mine.Count);
            Assert.False(MouthRules.Covers(Face("modded"), mine));
            Assert.True(MouthRules.Covers(Face("572b7f1624597762ae139822"), null, mine));
            Assert.False(MouthRules.Covers(Shield(false, false), null, mine));     // a listed visor still opens
            Assert.True(MouthRules.Covers(Shield(true, false), null, mine));
            Assert.Empty(MouthRules.Ids(null));
        }

        [Fact]
        public void NoItemIsInBothTables() => Assert.False(MouthRules.Open.Overlaps(MouthRules.Covering));
    }
}
