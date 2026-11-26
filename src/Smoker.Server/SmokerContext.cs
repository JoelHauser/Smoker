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

        LoadVariantFiles();
    }

    /// <summary>Variant files: one variant per *.json in the mod's variants folder, read
    /// after config.json's own variants and never written back. A file that doesn't parse is reported by name and skipped;
    /// a variant whose id or item ids are already taken is skipped by the validation like any other duplicate.</summary>
    private void LoadVariantFiles()
    {
        VariantsDirectory = Path.Combine(ModDirectory, "variants");
        if (!Directory.Exists(VariantsDirectory))
        {
            return;
        }

        foreach (var file in Directory.GetFiles(VariantsDirectory, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var v = JsonSerializer.Deserialize<VariantConfig>(File.ReadAllText(file), SmokerJson.Read);
                if (v == null)
                {
                    FileErrors.Add($"{Path.GetFileName(file)} is empty");
                    continue;
                }

                FileVariants.Add((Path.GetFileName(file), v));
            }
            catch (Exception ex)
            {
                FileErrors.Add($"{Path.GetFileName(file)} is not a valid variant file ({ex.Message.Split('\n')[0]})");
            }
        }
    }

    public string VariantsDirectory { get; private set; } = "";

    /// <summary>Variants from the variants folder, with their file names.</summary>
    public List<(string File, VariantConfig Variant)> FileVariants { get; } = [];

    public List<string> FileErrors { get; } = [];

    public string ModDirectory { get; }
    public string DataDirectory { get; }
    public SmokerConfig Config { get; }
    public bool ConfigCreated { get; }
    public bool ConfigUpgraded { get; }
    public string? ConfigError { get; }

    private static string Normalize(string json) => string.Concat(json.Where(c => !char.IsWhiteSpace(c)));
}
