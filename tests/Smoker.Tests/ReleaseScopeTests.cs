using Smoker.Client;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>Release scope (Joel, 2026-11-27): both match light-ups are held back and armed smoking is experimental.
    /// The F12 entries bind these defaults (Ignition.MatchesDefault, ArmedSmoke.DefaultOn), so a fresh install has both
    /// off; with matches off, neither match id counts as something to light with and neither match tool is supported,
    /// so Ignition.Choose and LighterRule.HasLighter skip them and nothing can pick a match clip. The lighters are
    /// unaffected. (BepInEx isn't loadable here: the tests drive the same gate with the setting passed in.)</summary>
    public class ReleaseScopeTests
    {
        private const string Classic = "57347b8b24597737dd42e192";
        private const string Hunting = "5e2af2bc86f7746d3f3c33fc";

        [Fact]
        public void ReleaseDefaultsAreOff()
        {
            Assert.False(Ignition.MatchesDefault);
            Assert.False(ArmedSmoke.DefaultOn);
        }

        [Fact]
        public void MatchesNeverCountByDefault()
        {
            var on = Ignition.MatchesDefault;
            Assert.False(Ignition.Counts(Classic, on));
            Assert.False(Ignition.Counts(Hunting, on));
            Assert.False(Ignition.Supported(Tool.Matches, on));
            Assert.False(Ignition.Supported(Tool.HuntingMatches, on));
        }

        [Fact]
        public void ExperimentalSettingBringsThemBack()
        {
            Assert.True(Ignition.Counts(Classic, true));
            Assert.True(Ignition.Counts(Hunting, true));
        }

        [Fact]
        public void LightersStillCount()
        {
            foreach (var id in new[] { "56742c284bdc2d98058b456d", "56742c2e4bdc2d95058b456d", "5939a00786f7742fe8132936", "5e2af37686f774755a234b65" })
            {
                Assert.True(Ignition.Counts(id, false), id);
            }

            Assert.True(Ignition.Supported(Tool.Disposable, false));
            Assert.True(Ignition.Supported(Tool.Zibbo, false));
            Assert.True(Ignition.Supported(Tool.GoldZibbo, false));
            Assert.True(Ignition.Supported(Tool.SurvL, false));
        }

        [Fact]
        public void EveryMatchIdIsGated()
        {
            // every id in the tool table that maps to a match is one the gate catches
            foreach (var pair in Ignition.Tools)
            {
                if (Ignition.IsMatch(pair.Value))
                {
                    Assert.False(Ignition.Counts(pair.Key, false), pair.Key);
                }
            }
        }
    }
}
