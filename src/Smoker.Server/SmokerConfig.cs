using System.Text.Json;
using System.Text.Json.Serialization;

namespace Smoker.Server;

/// <summary>config.json. The property names are the file's keys (camelCase): renaming one loses that setting from every
/// existing file, so they stay as they are.</summary>
public sealed class SmokerConfig
{
    public bool Enabled { get; set; } = true;
    public PackConfig Packs { get; set; } = new();

    /// <summary>Every kind of cigarette pack (SmokerVariants.cs). Adding a brand = adding an entry here; see docs/variants.md.</summary>
    public List<VariantConfig> Variants { get; set; } = Smoker.Server.Variants.Defaults();
}

public sealed class PackConfig
{
    /// <summary>Old setting, kept so existing configs still work: an id listed here that no variant has becomes a plain
    /// variant of its own. New packs go in variants.</summary>
    public List<string> Ids { get; set; } =
    [
        "573475fb24597737fb1379e1",
        "573476d324597737da2adc13",
        "573476f124597737e04bf328",
        "5734770f24597738025ee254",
    ];

    public int Cigarettes { get; set; } = 20;

    public double SmokeSeconds { get; set; } = 7.4;

    public bool RequireLighter { get; set; } = false;

    // Lighters that count as "something to light it with". The order is also the client's preference when several are
    // carried (the first one carried is the one used and shown). The two match ids stay listed for the client's F12
    // "Experimental: matches" setting; with it off (the default) the client skips them.
    public List<string> LighterIds { get; set; } =
    [
        "56742c284bdc2d98058b456d",     // Crickent lighter
        "56742c2e4bdc2d95058b456d",     // Zibbo lighter
        "5e2af37686f774755a234b65",     // SurvL Survivor Lighter
        "5e2af2bc86f7746d3f3c33fc",     // Hunting matches
        "57347b8b24597737dd42e192",     // Classic matches
        "5939a00786f7742fe8132936",     // Golden Zibbo lighter
    ];

    public string UsePrefab { get; set; } = "assets/content/weapons/usable_items/item_food_snacker_beef/item_food_snacker_beef_container.bundle";

    /// <summary>The sound of moving a pack about the inventory (the game's ItemSound). Empty: the pack's own (a cigarette pack's, "generic").</summary>
    public string ItemSound { get; set; } = "";

    public double EnergyPerCigarette { get; set; } = 3;
    public double HydrationPerCigarette { get; set; } = -0.5;
    public double PainReliefSeconds { get; set; } = 180;

    public bool Describe { get; set; } = true;
}

public static class SmokerJson
{
    public static readonly JsonSerializerOptions Read = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static readonly JsonSerializerOptions Write = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };
}
