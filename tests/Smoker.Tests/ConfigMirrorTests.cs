using System;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Xunit;
using ClientConfig = Smoker.Client.SmokerConfig;
using ClientVariant = Smoker.Client.VariantInfo;
using ServerConfig = Smoker.Server.SmokerConfig;

namespace Smoker.Tests
{
    /// <summary>The client keeps its own copy of the config it reads from the server (Models.cs): its defaults are what it
    /// uses before the server answers, and its field names are what it reads from the server's JSON. These catch the two
    /// drifting apart.</summary>
    public class ConfigMirrorTests
    {
        private static readonly JsonSerializerSettings ClientRead = new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace };

        /// <summary>Before the server answers, the client must already agree with the server's defaults.</summary>
        [Fact]
        public void ClientDefaultsMatchTheServer()
        {
            var server = new ServerConfig();
            var client = new ClientConfig();
            Assert.Equal(server.Enabled, client.Enabled);
            Assert.Equal(server.Packs.Ids, client.Packs.Ids);
            Assert.Equal(server.Packs.LighterIds, client.Packs.LighterIds);
            Assert.Equal(server.Packs.RequireLighter, client.Packs.RequireLighter);
        }

        /// <summary>What the server sends (its own serializer) read by the client (its own reader) keeps every value.</summary>
        [Fact]
        public void ServerJsonReadsIntoTheClient()
        {
            var server = new ServerConfig();
            server.Enabled = false;
            server.Packs.RequireLighter = true;
            server.Packs.Ids = new() { "aaaaaaaaaaaaaaaaaaaaaaaa" };
            server.Packs.LighterIds = new() { "bbbbbbbbbbbbbbbbbbbbbbbb", "cccccccccccccccccccccccc" };
            var json = System.Text.Json.JsonSerializer.Serialize(server, Smoker.Server.SmokerJson.Write);
            var client = JsonConvert.DeserializeObject<ClientConfig>(json, ClientRead);
            Assert.False(client.Enabled);
            Assert.True(client.Packs.RequireLighter);
            Assert.Equal(server.Packs.Ids, client.Packs.Ids);
            Assert.Equal(server.Packs.LighterIds, client.Packs.LighterIds);
        }

        /// <summary>Every per-brand field the client reads is one the server sends, and the values survive the trip.</summary>
        [Fact]
        public void VariantFieldsMatch()
        {
            var sent = typeof(Smoker.Server.ResolvedVariant).GetProperties().Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var read = typeof(ClientVariant).GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.Name).ToList();
            Assert.DoesNotContain(read, n => !sent.Contains(n));

            var variant = new Smoker.Server.ResolvedVariant
            {
                Id = "strike_blue", VariantId = "strike_blue", ItemId = "6c1a8e2f4b7d9035e1f2a3b4", Cloned = true, Cigarette = "Strike",
                PackTint = "#6FA8DC", PackLayout = "faces", PackGloss = 0.4, BandColor = "#112233", TobaccoTexture = "t.png", CigaretteGloss = true,
                DurationScale = 0.8, RequireLighter = true, EnergyDrainPercent = 25, EnergyDrainDelay = 5, EnergyDrainDuration = 300,
                Cigar = "robusto", CigarLeafTexture = "l.png", CigarTrimTexture = "b.png", CigarTrimNormal = "bn.png", CigarBoxTexture = "x.png", CigarBoxNormal = "xn.png",
            };
            var json = System.Text.Json.JsonSerializer.Serialize(variant, Smoker.Server.SmokerJson.Write);
            var client = JsonConvert.DeserializeObject<ClientVariant>(json, ClientRead);
            Assert.Equal("strike_blue", client.Id);
            Assert.Equal(variant.ItemId, client.ItemId);
            Assert.True(client.Cloned);
            Assert.Equal("Strike", client.Cigarette);
            Assert.Equal("#6FA8DC", client.PackTint);
            Assert.Equal("faces", client.PackLayout);
            Assert.Equal(0.4f, client.PackGloss.Value, 5);
            Assert.Equal("#112233", client.BandColor);
            Assert.Equal("t.png", client.TobaccoTexture);
            Assert.True(client.CigaretteGloss);
            Assert.Equal(0.8f, client.DurationScale.Value, 5);
            Assert.True(client.RequireLighter);
            Assert.Equal(25f, client.EnergyDrainPercent.Value, 5);
            Assert.Equal(5f, client.EnergyDrainDelay.Value, 5);
            Assert.Equal(300f, client.EnergyDrainDuration.Value, 5);
            Assert.Equal(("robusto", "l.png", "b.png", "bn.png", "x.png", "xn.png"),
                (client.Cigar, client.CigarLeafTexture, client.CigarTrimTexture, client.CigarTrimNormal, client.CigarBoxTexture, client.CigarBoxNormal));
        }
    }
}
