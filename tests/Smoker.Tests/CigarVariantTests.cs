using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Smoker.Client;
using Smoker.Server;
using Xunit;

namespace Smoker.Tests
{
    /// <summary>A pack that is a box of cigars (look.cigar): only cigars there are animations for, its art named and checked like the
    /// rest, and its item model the shut box, whole and the right way round.</summary>
    public class CigarVariantTests
    {
        /// <summary>A server mod only loads on the SPT it was built against or a newer one: one build for every 4.1.x must ask for 4.1.0
        /// (2026-12-25: built on 4.1.7, a 4.1.6 server left it out and the profile holding its packs would not load).</summary>
        [Fact]
        public void TheServerModLoadsOnEvery41()
        {
            var asked = typeof(SmokerDatabase).Assembly.GetReferencedAssemblies().Where(a => a.Name!.StartsWith("SPTarkov")).ToList();
            Assert.NotEmpty(asked);
            Assert.All(asked, a => Assert.Equal(new Version(4, 1, 0, 0), a.Version));
        }

        private static List<string> Check(string look)
        {
            var v = JsonSerializer.Deserialize<VariantConfig>(
                @"{ ""id"": ""old_port"", ""itemId"": ""674a1b2c9f3e4d5a6b7c8d9e"", ""cloneFrom"": ""573476d324597737da2adc13"", ""name"": ""Old Port"", ""look"": " + look + " }",
                SmokerJson.Read);
            return Variants.Validate(v, new Smoker.Server.SmokerConfig(), id => id == "573476d324597737da2adc13", new HashSet<string>(), new HashSet<string>());
        }

        [Fact]
        public void EveryCigarTheServerTakesHasABoxAndTheOtherWayRound()
        {
            Assert.Equal(CigarBoxDesign.All.Select(d => d.Key).OrderBy(i => i), Variants.Cigars.OrderBy(i => i));
            Assert.Same(CigarBoxDesign.Gavan, CigarBoxDesign.For("Robusto"));
            Assert.Same(CigarBoxDesign.Dozor, CigarBoxDesign.For("panetela"));
            Assert.Same(CigarBoxDesign.Port, CigarBoxDesign.For("robusto_wide"));
            Assert.Null(CigarBoxDesign.For(null));
            Assert.Null(CigarBoxDesign.For(""));
        }

        [Fact]
        public void CigarFieldsAreChecked()
        {
            Assert.Empty(Check(@"{ ""cigar"": ""robusto"" }"));
            Assert.Empty(Check(@"{ ""cigar"": ""panetela"", ""cigarLeafTexture"": ""a.leaf.png"", ""cigarTrimTexture"": ""a.trim.png"", ""cigarTrimNormal"": ""a.trimn.png"", ""cigarBoxTexture"": ""a.box.png"", ""cigarBoxNormal"": ""a.boxn.png"" }"));
            Assert.Contains("look.cigar 'churchill'", Assert.Single(Check(@"{ ""cigar"": ""churchill"" }")));
            Assert.Contains("look.cigar must say", Assert.Single(Check(@"{ ""cigarTrimTexture"": ""a.png"" }")));
            Assert.Contains("cigarBoxTexture", Assert.Single(Check(@"{ ""cigar"": ""robusto"", ""cigarBoxTexture"": ""../a.png"" }")));
        }

        [Theory]
        [InlineData("robusto")]
        [InlineData("panetela")]
        [InlineData("robusto_wide")]
        public void TheItemModelIsTheShutBoxLyingAsAPackDoes(string cigar)
        {
            var d = CigarBoxDesign.For(cigar);
            var m = CigarBoxShape.AsPack(d, 0.01f, 0.002f, -0.03f);
            Assert.Single(m.Submeshes);
            Assert.Equal(CigarBoxShape.Body(d).Submeshes[0].Count + CigarBoxShape.Lid(d).Submeshes[0].Count, m.Submeshes[0].Count);
            var at = Enumerable.Range(0, m.Count).Select(m.At).ToArray();
            Assert.Equal(0.002f, at.Min(p => p.Y), 4);
            Assert.Equal(0.002f + d.Height, at.Max(p => p.Y), 4);
            Assert.InRange(at.Max(p => p.X) - 0.01f, d.Width * 0.5f - 1e-5f, d.Width * 0.5f + 1e-5f);

            // wound outward: every triangle faces the way its points are shaded
            var t = m.Submeshes[0];
            for (var i = 0; i < t.Count; i += 3)
            {
                var n = CigaretteArt.V3.Cross(at[t[i + 1]] - at[t[i]], at[t[i + 2]] - at[t[i]]);
                if (n.Length > 1e-12f)
                {
                    Assert.True(CigaretteArt.V3.Dot(n, m.NormalAt(t[i]) + m.NormalAt(t[i + 1]) + m.NormalAt(t[i + 2])) >= -1e-9f);
                }
            }

            // the lid is the pack's front, its picture as upright as the front's: right and up the same way
            var front = PackLayout.Frame(PackLayout.Face.Front);
            var side = d.Sides["LidTop"];
            CigaretteArt.V3 Turned(CigaretteArt.V3 v) => new CigaretteArt.V3(v.X, -v.Y, -v.Z);
            foreach (var (box, pack) in new[] { (side.Normal, front.Normal), (side.Up, front.Up), (side.Right, front.Right) })
            {
                Assert.True((Turned(box) - pack).Length < 1e-5f);
            }
        }
    }
}
