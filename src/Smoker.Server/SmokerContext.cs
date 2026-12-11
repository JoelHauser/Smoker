using System.Text.Json;
using SPTarkov.DI.Annotations;

namespace Smoker.Server;

/// <summary>The mod's folder and settings, read once at server start: config.json (written with the defaults when missing,
/// brought up to date when options were added or removed: the previous file is kept as config.json.bak) and the variant
/// files in variants/. Problems are collected in Notes for SmokerDatabase to log; a broken config.json is left untouched
/// and the defaults are used.</summary>
[Injectable(InjectionType.Singleton)]
public sealed class SmokerContext
{
    public SmokerContext()
    {
        var location = typeof(SmokerContext).Assembly.Location;
        ModDirectory = (string.IsNullOrEmpty(location) ? null : Path.GetDirectoryName(location))
                       ?? Path.Combine(AppContext.BaseDirectory, "user", "mods", "Smoker");
        Config = LoadConfig(Path.Combine(ModDirectory, "config.json"));
        VariantsDirectory = Path.Combine(ModDirectory, "variants");
        LoadVariantFiles();
    }

    public string ModDirectory { get; }
    public string VariantsDirectory { get; }
    public SmokerConfig Config { get; }

    /// <summary>Variants from the variants folder, with their file names (read after config.json's own; never written back).</summary>
    public List<(string File, VariantConfig Variant)> FileVariants { get; } = [];

    /// <summary>Variant files that couldn't be read, by name and why.</summary>
    public List<string> FileErrors { get; } = [];

    /// <summary>What happened to config.json, for the log: (is a warning, message).</summary>
    public List<(bool Warning, string Message)> Notes { get; } = [];

    private SmokerConfig LoadConfig(string path)
    {
        if (!File.Exists(path))
        {
            var fresh = new SmokerConfig();
            TryWrite(path, Serialize(fresh), $"Wrote the default config to {path}.");
            return fresh;
        }

        string text;
        SmokerConfig config;
        try
        {
            text = File.ReadAllText(path);
            config = JsonSerializer.Deserialize<SmokerConfig>(text, SmokerJson.Read) ?? new SmokerConfig();
        }
        catch (Exception ex)
        {
            Notes.Add((true, $"config.json can't be read, using the defaults (the file is left as it is): {ex.Message}"));
            return new SmokerConfig();
        }

        foreach (var note in Upgrade(config))
        {
            Notes.Add((false, note));
        }

        var upgraded = Serialize(config);
        if (!string.Equals(Normalize(upgraded), Normalize(text), StringComparison.Ordinal))
        {
            try
            {
                File.Copy(path, path + ".bak", overwrite: true);
            }
            catch (Exception ex)
            {
                // (a read-only or locked file: without the copy the player's own file isn't overwritten)
                Notes.Add((true, $"config.json needs this version's options but could not be backed up first, left as it is: {ex.Message}"));
                return config;
            }

            TryWrite(path, upgraded, "Updated config.json to this version's options (your values are kept; the previous file is config.json.bak).");
        }

        return config;
    }

    /// <summary>A brand that was a default and was taken out (id, item id). Configs written while it was a default still
    /// list it: the entry is deleted there (Joel 2026-12-07: the Wilston Menthol is gone from the mod; no profile on his server
    /// held one, and none was ever released). A variant of the player's own is never touched.</summary>
    private static readonly (string Id, string ItemId)[] RemovedDefaults = [("wilston_menthol", "6b08abfe0e966668cdd164a1")];

    /// <summary>Classic and hunting matches: in the lighter list until 2026-12-07, when matches left the mod (Joel). Taken out of
    /// an older config's list, so carrying only matches is carrying nothing to light with, as it was.</summary>
    internal static readonly string[] RemovedLighters = ["57347b8b24597737dd42e192", "5e2af2bc86f7746d3f3c33fc"];

    /// <summary>A config from an older version, completed: brands that stopped being defaults are deleted. (Its old
    /// effectProfiles and buffSets, from the buzz, are ignored when read and left out when the file is rewritten.) What it
    /// did, for the log.</summary>
    public static List<string> Upgrade(SmokerConfig config)
    {
        var notes = new List<string>();
        if (config.Packs is { ItemSound: "food_snack" })
        {
            config.Packs.ItemSound = "";          // (the old default: every pack sounded like food when moved)
            notes.Add("packs.itemSound: the old default (food) is gone; packs keep their own sound when moved.");
        }

        var matches = config.Packs?.LighterIds?.RemoveAll(id => RemovedLighters.Contains(id, StringComparer.OrdinalIgnoreCase)) ?? 0;
        if (matches > 0)
        {
            notes.Add("packs.lighterIds: matches are no longer part of the mod and were taken out of the list.");
        }

        var removed = config.Variants?.RemoveAll(v => v != null &&
            RemovedDefaults.Any(r => r.Id == v.Id && string.Equals(r.ItemId, v.ItemId, StringComparison.OrdinalIgnoreCase))) ?? 0;
        if (removed > 0)
        {
            notes.Add($"{removed} variant(s) no longer part of the mod removed: {string.Join(", ", RemovedDefaults.Select(r => r.Id))}.");
        }

        return notes;
    }

    /// <summary>One variant per *.json in variants/, in name order. A file that doesn't parse is reported and skipped;
    /// duplicates are caught later by the validation, like any other.</summary>
    private void LoadVariantFiles()
    {
        if (!Directory.Exists(VariantsDirectory))
        {
            return;
        }

        foreach (var file in Directory.GetFiles(VariantsDirectory, "*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(file);
            try
            {
                var v = JsonSerializer.Deserialize<VariantConfig>(File.ReadAllText(file), SmokerJson.Read);
                if (v == null)
                {
                    FileErrors.Add($"{name} is empty");
                    continue;
                }

                FileVariants.Add((name, v));
            }
            catch (Exception ex)
            {
                FileErrors.Add($"{name} is not a valid variant file ({ex.Message.Split('\n')[0]})");
            }
        }
    }

    /// <summary>Written whole or not at all (a temporary file moved into place).</summary>
    private void TryWrite(string path, string text, string done)
    {
        try
        {
            var temp = path + ".tmp";
            File.WriteAllText(temp, text);
            File.Move(temp, path, overwrite: true);
            Notes.Add((false, done));
        }
        catch (Exception ex)
        {
            Notes.Add((true, $"could not write {path}: {ex.Message}"));
        }
    }

    private static string Serialize(SmokerConfig config) => JsonSerializer.Serialize(config, SmokerJson.Write);

    private static string Normalize(string json) => string.Concat(json.Where(c => !char.IsWhiteSpace(c)));
}
