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

    public Dictionary<string, EffectProfile> EffectProfiles { get; set; } = new() { ["standard"] = new EffectProfile() };

    public Dictionary<string, List<BuffConfig>> BuffSets { get; set; } = DefaultBuffSets();

    /// <summary>The standard buzz: 4 minutes calmer and sharper with a minute's healing at the start, then a minute's
    /// comedown.</summary>
    private static Dictionary<string, List<BuffConfig>> DefaultBuffSets()
    {
        const double buzz = 240, comedown = 60;
        return new()
        {
            [PackDescription.StandardBuzz] =
            [
                BuffConfig.Rate("HealthRate", 1, 60),
                BuffConfig.Skill("StressResistance", 15, buzz),
                BuffConfig.Skill("Attention", 10, buzz),
                BuffConfig.Skill("Perception", 10, buzz),
                BuffConfig.Skill("Endurance", 10, buzz),
                BuffConfig.Skill("StressResistance", -10, comedown, after: buzz),
                BuffConfig.Rate("EnergyRate", -0.08, comedown, after: buzz),
            ],
        };
    }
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

    public string ItemSound { get; set; } = "food_snack";

    public double EnergyPerCigarette { get; set; } = 3;
    public double HydrationPerCigarette { get; set; } = -0.5;
    public double PainReliefSeconds { get; set; } = 180;

    public bool Describe { get; set; } = true;
}

/// <summary>One entry of a buff set, as the game's stimulator buffs take it. Delay counts from the end of the smoke; the
/// game starts every buff at least 1 s in.</summary>
public sealed class BuffConfig
{
    /// <summary>A skill raised (or lowered) by `value` levels for `seconds`, starting `after` seconds past the first.</summary>
    public static BuffConfig Skill(string skill, double value, double seconds, double after = 0) =>
        new() { BuffType = "SkillRate", SkillName = skill, Value = value, Duration = seconds, Delay = 1 + after };

    /// <summary>A rate (HealthRate, EnergyRate, StaminaRate...) changed by `perSecond` for `seconds`, starting `after`
    /// seconds past the first.</summary>
    public static BuffConfig Rate(string type, double perSecond, double seconds, double after = 0) =>
        new() { BuffType = type, Value = perSecond, Duration = seconds, Delay = 1 + after };

    public string BuffType { get; set; } = "";
    public double Chance { get; set; } = 1;
    public double Delay { get; set; } = 1;
    public double Duration { get; set; }
    public double Value { get; set; }
    public bool AbsoluteValue { get; set; } = true;
    public string SkillName { get; set; } = "";
    public List<string>? AppliesTo { get; set; }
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
