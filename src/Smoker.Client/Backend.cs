using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SPT.Common.Http;

namespace Smoker.Client
{
    internal static class Backend
    {
        public static SmokerConfig Config { get; private set; } = new SmokerConfig();

        public static HashSet<string> PackIds { get; private set; } = new HashSet<string>(new SmokerConfig().Packs.Ids);

        /// <summary>Every pack kind by item template id (from the server; empty until the server answered).</summary>
        public static Dictionary<string, VariantInfo> Variants { get; private set; } = new Dictionary<string, VariantInfo>();

        private static readonly JsonSerializerSettings Read = new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace };

        /// <summary>Asked once at start-up (blocking, before the profile's items exist): a new brand's packs must be known when
        /// the inventory is built, not only from the first raid on. Without an answer the vanilla packs still work.</summary>
        public static void LoadConfig()
        {
            try
            {
                var json = RequestHandler.GetJson("/smoker/config");
                var response = JsonConvert.DeserializeObject<ConfigResponse>(json, Read);
                Apply(response?.Config, response?.Variants);
                SmokerPlugin.Log.LogInfo($"Smoker: {Variants.Count} pack kind(s) from the server: " +
                                         string.Join(", ", Variants.Values.Select(v => v.Id + (v.Cloned ? " (new)" : ""))));
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker: could not read the server's config at start-up ({ex.Message}); using the vanilla packs only");
            }
        }

        public static async Task<SavedState> LoadAsync()
        {
            var json = await RequestHandler.GetJsonAsync("/smoker/state");
            var response = JsonConvert.DeserializeObject<StateResponse>(json, Read);
            Apply(response?.Config, response?.Variants);
            return response?.State ?? new SavedState();
        }

        private static void Apply(SmokerConfig config, List<VariantInfo> variants)
        {
            if (config == null)
            {
                return;
            }

            Config = config;
            if (variants != null)
            {
                Variants = variants.Where(v => v != null && !string.IsNullOrEmpty(v.ItemId)).GroupBy(v => v.ItemId).ToDictionary(g => g.Key, g => g.First());
                PackIds = new HashSet<string>(Variants.Keys);
            }
            else
            {
                // an older server mod: the pack list only
                PackIds = new HashSet<string>(config.Packs?.Ids ?? new List<string>());
            }
        }

        public static VariantInfo VariantOf(string templateId) =>
            templateId != null && Variants.TryGetValue(templateId, out var v) ? v : null;

        public static async Task SaveAsync(SavedState state)
        {
            try
            {
                await RequestHandler.PostJsonAsync("/smoker/save", JsonConvert.SerializeObject(state));
            }
            catch (Exception ex)
            {
                SmokerPlugin.Log.LogWarning($"Smoker could not save addiction state: {ex.Message}");
            }
        }
    }
}
