using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SPT.Common.Http;

namespace Smoker.Client
{
    internal static class Backend
    {
        public static SmokerConfig Config { get; private set; } = new SmokerConfig();

        public static HashSet<string> PackIds { get; private set; } = new HashSet<string>(new SmokerConfig().Packs.Ids);

        private static readonly JsonSerializerSettings Read = new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace };

        public static async Task<SavedState> LoadAsync()
        {
            var json = await RequestHandler.GetJsonAsync("/smoker/state");
            var response = JsonConvert.DeserializeObject<StateResponse>(json, Read);
            if (response?.Config != null)
            {
                Config = response.Config;
                PackIds = new HashSet<string>(response.Config.Packs?.Ids ?? new List<string>());
            }

            return response?.State ?? new SavedState();
        }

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
