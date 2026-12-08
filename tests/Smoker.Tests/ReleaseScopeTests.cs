using System.Linq;
using Smoker.Client;
using Xunit;
using ClientConfig = Smoker.Client.SmokerConfig;
using ServerConfig = Smoker.Server.SmokerConfig;
using SmokerContext = Smoker.Server.SmokerContext;

namespace Smoker.Tests
{
    /// <summary>Release scope. Smoking with the weapon ready is the default mode since 2026-12-03. Matches left the mod on
    /// 2026-12-07 (Joel): no match is a tool, neither default lighter list holds one, and an older config's list loses them,
    /// so carrying only matches is carrying nothing to light with.</summary>
    public class ReleaseScopeTests
    {
        private const string Classic = "57347b8b24597737dd42e192";
        private const string Hunting = "5e2af2bc86f7746d3f3c33fc";

        [Fact]
        public void WeaponReadyIsTheDefaultMode() => Assert.Equal(SmokingMode.WeaponReady, default(SmokingMode));

        [Fact]
        public void NoMatchIsATool()
        {
            Assert.False(Ignition.Tools.ContainsKey(Classic));
            Assert.False(Ignition.Tools.ContainsKey(Hunting));
            Assert.Equal(new[] { "Disposable", "Zibbo", "GoldZibbo", "SurvL" }, System.Enum.GetNames(typeof(Tool)));
        }

        [Fact]
        public void NoMatchIsInTheDefaultLighterLists()
        {
            foreach (var id in new[] { Classic, Hunting })
            {
                Assert.DoesNotContain(id, new ClientConfig().Packs.LighterIds);
                Assert.DoesNotContain(id, new ServerConfig().Packs.LighterIds);
            }
        }

        [Fact]
        public void AnOlderConfigLosesItsMatches()
        {
            var config = new ServerConfig();
            config.Packs.LighterIds = new() { "56742c284bdc2d98058b456d", Hunting, Classic, "5939a00786f7742fe8132936" };
            var notes = SmokerContext.Upgrade(config);
            Assert.Equal(new[] { "56742c284bdc2d98058b456d", "5939a00786f7742fe8132936" }, config.Packs.LighterIds.ToArray());
            Assert.Contains(notes, n => n.Contains("lighterIds"));
            Assert.Empty(SmokerContext.Upgrade(config));                // once only
        }

        [Fact]
        public void TheLightersStayTools()
        {
            foreach (var id in new[] { "56742c284bdc2d98058b456d", "56742c2e4bdc2d95058b456d", "5939a00786f7742fe8132936", "5e2af37686f774755a234b65" })
            {
                Assert.True(Ignition.Tools.ContainsKey(id), id);
            }
        }
    }
}
