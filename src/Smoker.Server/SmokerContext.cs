using System.Text.Json;
using SPTarkov.DI.Annotations;

namespace Smoker.Server;

[Injectable(InjectionType.Singleton)]
public sealed class SmokerContext
{
    public SmokerContext()
    {
        var location = typeof(SmokerContext).Assembly.Location;
        ModDirectory = (string.IsNullOrEmpty(location) ? null : Path.GetDirectoryName(location))
                       ?? Path.Combine(AppContext.BaseDirectory, "user", "mods", "Smoker");
        DataDirectory = Path.Combine(ModDirectory, "data");

        var path = Path.Combine(ModDirectory, "config.json");
        try
        {
            if (File.Exists(path))
            {
                var text = File.ReadAllText(path);
                Config = JsonSerializer.Deserialize<SmokerConfig>(text, SmokerJson.Read) ?? new SmokerConfig();

                foreach (var (name, entries) in new SmokerConfig().BuffSets)
                {
                    Config.BuffSets.TryAdd(name, entries);
                }

                Config.EffectProfiles.TryAdd("standard", new EffectProfile());

                var upgraded = JsonSerializer.Serialize(Config, SmokerJson.Write);
                if (!string.Equals(Normalize(upgraded), Normalize(text), StringComparison.Ordinal))
                {
                    File.WriteAllText(path, upgraded);
                    ConfigUpgraded = true;
                }
            }
            else
            {
                Config = new SmokerConfig();
                File.WriteAllText(path, JsonSerializer.Serialize(Config, SmokerJson.Write));
                ConfigCreated = true;
            }
        }
        catch (Exception ex)
        {
            ConfigError = $"config.json is invalid, using defaults: {ex.Message}";
            Config = new SmokerConfig();
        }
    }

    public string ModDirectory { get; }
    public string DataDirectory { get; }
    public SmokerConfig Config { get; }
    public bool ConfigCreated { get; }
    public bool ConfigUpgraded { get; }
    public string? ConfigError { get; }

    private static string Normalize(string json) => string.Concat(json.Where(c => !char.IsWhiteSpace(c)));
}
