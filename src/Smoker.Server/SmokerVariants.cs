using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using SPTarkov.Server.Core.Models.Common;

namespace Smoker.Server;

/// <summary>One kind of cigarette pack. The four vanilla packs are variants with no <see cref="CloneFrom"/> (their own item);
/// a new brand clones a vanilla pack under a new, fixed item id. Three separate concerns, deliberately apart: how it looks
/// (<see cref="Look"/>), what smoking it does (<see cref="Gameplay"/>) and how you find it (<see cref="Loot"/>, <see cref="Trade"/>).
/// A rare pack is not a stronger one unless its gameplay says so.</summary>
public sealed class VariantConfig
{
    /// <summary>Stable key, lowercase letters, digits, '_' or '-'. Logs and the client use it; never reuse one.</summary>
    public string Id { get; set; } = "";

    public bool Enabled { get; set; } = true;

    /// <summary>The item template id (24 hex). Vanilla variants: the game's id. New variants: a fixed id of your own that
    /// no other item uses; it is saved in profiles, so never change it once the variant has been in a raid.</summary>
    public string ItemId { get; set; } = "";

    /// <summary>For a new variant: the vanilla pack it copies (model, size, sounds, base loot spots). Empty for vanilla packs.</summary>
    public string? CloneFrom { get; set; }

    /// <summary>Item text (English, used for every language). Required for new variants; empty keeps the game's text.</summary>
    public string? Name { get; set; }
    public string? ShortName { get; set; }
    public string? Description { get; set; }

    public VariantLook Look { get; set; } = new();
    public VariantGameplay Gameplay { get; set; } = new();
    public VariantLoot Loot { get; set; } = new();
    public VariantTrade? Trade { get; set; }
}

public sealed class VariantLook
{
    /// <summary>The cigarette's look in the hands: Generic, Apollo, Malboro, Wilston or Strike. Empty: the base pack's.</summary>
    public string Cigarette { get; set; } = "";

    /// <summary>Optional pack artwork: a PNG or JPG file name in BepInEx/plugins/Smoker/art (the client's folder). It replaces
    /// the pack texture on this variant's models only (inventory icon, inspect, loot in the world).</summary>
    public string? PackTexture { get; set; }

    /// <summary>Optional colour multiplied over the pack's texture, "#RRGGBB". Works with or without PackTexture.</summary>
    public string? PackTint { get; set; }

    /// <summary>The shader texture the artwork goes on. Leave as is unless the pack model uses another slot.</summary>
    public string TextureProperty { get; set; } = "_MainTex";

    /// <summary>How PackTexture maps onto the pack: "atlas" (default) is a full copy of the game's shared 2048 px scrap_d
    /// atlas with this pack's patch repainted; "faces" is Smoker's own six-face layout (docs/templates), much sharper.</summary>
    public string PackLayout { get; set; } = "atlas";

    /// <summary>Optional pack normal map (PNG, tangent space, green up), in the same layout as PackTexture. With the faces
    /// layout and no normal map the pack is drawn flat.</summary>
    public string? PackNormal { get; set; }

    /// <summary>Optional gloss 0..1 for the whole pack (the game reads the artwork's alpha as gloss). Empty: the PNG's own
    /// alpha, or 0.18 (the vanilla packs' average) when it has none.</summary>
    public double? PackGloss { get; set; }

    /// <summary>Optional cigarette paper (PNG, u round the cigarette, v from the filter joint to the lit end).</summary>
    public string? PaperTexture { get; set; }

    /// <summary>Optional tipping paper round the filter (u round, v from the mouth end to the band).</summary>
    public string? FilterTexture { get; set; }

    /// <summary>Optional mouth end: the filter's last 4 mm round the side (u 0..0.75) and its end face (a disc in u 0.75..1).</summary>
    public string? FilterEndTexture { get; set; }

    /// <summary>Optional colour of the thin band where the tipping meets the paper, "#RRGGBB".</summary>
    public string? BandColor { get; set; }
}

public sealed class VariantGameplay
{
    /// <summary>Cigarettes per pack; empty: packs.cigarettes.</summary>
    public int? Cigarettes { get; set; }

    /// <summary>Seconds one cigarette lasts when the client's 'Smoke duration' is 0; empty: packs.smokeSeconds.</summary>
    public double? SmokeSeconds { get; set; }

    /// <summary>Nicotine per cigarette relative to a standard cigarette (1). Scales exposure and addiction, not the buzz's length.</summary>
    public double Nicotine { get; set; } = 1;

    /// <summary>Name of an entry in effectProfiles.</summary>
    public string EffectProfile { get; set; } = "standard";
}

public sealed class VariantLoot
{
    /// <summary>New variants: how often it spawns, relative to its base pack (0.25 = a quarter as often, 0 = never). It is
    /// added wherever the base pack can spawn; the base pack's own chances are left alone.</summary>
    public double Rarity { get; set; } = 1;

    public bool Containers { get; set; } = true;
    public bool LooseLoot { get; set; } = true;
}

public sealed class VariantTrade
{
    /// <summary>Trader name (prapor, therapist, skier, peacekeeper, mechanic, ragman, jaeger) or id; empty: not sold.</summary>
    public string? Trader { get; set; }
    public double Price { get; set; }
    public string Currency { get; set; } = "RUB";
    public int LoyaltyLevel { get; set; } = 1;

    /// <summary>Packs in stock per restock; 0 = unlimited.</summary>
    public int Stock { get; set; } = 5;

    /// <summary>Roubles. Empty: the base pack's.</summary>
    public double? HandbookPrice { get; set; }
    public double? FleaPrice { get; set; }
}

/// <summary>What smoking one cigarette of a profile does. Stage 1 only names the buzz (a buff set); the effects overhaul
/// adds the phases.</summary>
public sealed class EffectProfile
{
    public string BuffSet { get; set; } = "Buffs_Smoker_Calm";
}

/// <summary>A variant that passed validation, as the client needs it.</summary>
public sealed class ResolvedVariant
{
    public string Id { get; set; } = "";
    public string ItemId { get; set; } = "";
    public bool Cloned { get; set; }
    public string Cigarette { get; set; } = "";
    public string? PackTexture { get; set; }
    public string? PackTint { get; set; }
    public string TextureProperty { get; set; } = "_MainTex";
    public string PackLayout { get; set; } = "atlas";
    public string? PackNormal { get; set; }
    public double? PackGloss { get; set; }
    public string? PaperTexture { get; set; }
    public string? FilterTexture { get; set; }
    public string? FilterEndTexture { get; set; }
    public string? BandColor { get; set; }
    public double Nicotine { get; set; } = 1;
    public string BuffSet { get; set; } = "";
}

public static class Variants
{
    public static readonly string[] CigaretteLooks = ["Generic", "Apollo", "Malboro", "Wilston", "Strike"];

    public static readonly string[] PackLayouts = ["atlas", "faces"];

    private static bool IsArtFile(string file) =>
        !file.Contains("..") && !Path.IsPathRooted(file) && !file.Contains('/') && !file.Contains('\\') &&
        new[] { ".png", ".jpg", ".jpeg" }.Contains(Path.GetExtension(file).ToLowerInvariant());

    public static readonly Dictionary<string, string> TraderIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["prapor"] = "54cb50c76803fa8b248b4571",
        ["therapist"] = "54cb57776803fa99248b456e",
        ["skier"] = "58330581ace78e27b8b10cee",
        ["peacekeeper"] = "5935c25fb3acc3127c3d8cd9",
        ["mechanic"] = "5a7c2eca46aef81a7ca2145d",
        ["ragman"] = "5ac3b934156ae10c4430e83c",
        ["jaeger"] = "5c0647fdd443bc2504c2d371",
    };

    public static readonly Dictionary<string, string> CurrencyIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RUB"] = "5449016a4bdc2d6f028b456f",
        ["USD"] = "5696686a4bdc2da3298b456a",
        ["EUR"] = "569668774bdc2da2298b4568",
    };

    public static readonly Dictionary<string, string> VanillaLooks = new()
    {
        ["573475fb24597737fb1379e1"] = "Apollo",
        ["573476d324597737da2adc13"] = "Malboro",
        ["573476f124597737e04bf328"] = "Wilston",
        ["5734770f24597738025ee254"] = "Strike",
    };

    public static List<VariantConfig> Defaults() =>
    [
        Vanilla("apollo", "573475fb24597737fb1379e1"),
        Vanilla("malboro", "573476d324597737da2adc13"),
        Vanilla("wilston", "573476f124597737e04bf328"),
        Vanilla("strike", "5734770f24597738025ee254"),
        // the documented example: a new brand made from existing assets only (the Wilston pack, tinted green; no new art)
        new VariantConfig
        {
            Id = "wilston_menthol",
            ItemId = "6b08abfe0e966668cdd164a1",
            CloneFrom = "573476f124597737e04bf328",
            Name = "Wilston Menthol cigarettes",
            ShortName = "Menthol",
            Description = "A pack of Wilston menthols. Same smoke, greener pack, harder to come by.",
            Look = new VariantLook { Cigarette = "Wilston", PackTint = "#8FE0B0" },
            Gameplay = new VariantGameplay { Nicotine = 0.8 },
            Loot = new VariantLoot { Rarity = 0.25 },
        },
    ];

    private static VariantConfig Vanilla(string id, string itemId) => new() { Id = id, ItemId = itemId };

    private static readonly Regex IdPattern = new("^[a-z0-9_-]{1,40}$");
    private static readonly Regex TintPattern = new("^#?[0-9a-fA-F]{6}([0-9a-fA-F]{2})?$");

    /// <summary>Checks one variant against the config and the item database. Returns the problems, each a sentence that says
    /// what to fix; an empty list means the variant can be used. Never throws.</summary>
    public static List<string> Validate(VariantConfig v, SmokerConfig config, Func<string, bool> itemExists, ISet<string> seenIds, ISet<string> seenItems)
    {
        var errors = new List<string>();
        if (!IdPattern.IsMatch(v.Id ?? ""))
        {
            errors.Add("id must be 1-40 lowercase letters, digits, '_' or '-'");
        }
        else if (!seenIds.Add(v.Id!))
        {
            errors.Add($"id '{v.Id}' is used by another variant");
        }

        if (!MongoId.IsValidMongoId(v.ItemId ?? ""))
        {
            errors.Add($"itemId '{v.ItemId}' is not a 24-character hex id");
        }
        else if (!seenItems.Add(v.ItemId!.ToLowerInvariant()))
        {
            errors.Add($"itemId {v.ItemId} is used by another variant");
        }

        var cloned = !string.IsNullOrEmpty(v.CloneFrom);
        if (cloned)
        {
            if (!MongoId.IsValidMongoId(v.CloneFrom!) || !itemExists(v.CloneFrom!))
            {
                errors.Add($"cloneFrom {v.CloneFrom} is not an item in the database (use one of the vanilla pack ids)");
            }

            if (MongoId.IsValidMongoId(v.ItemId ?? "") && itemExists(v.ItemId!))
            {
                errors.Add($"itemId {v.ItemId} already belongs to another item: pick a new, unused id");
            }

            if (string.IsNullOrWhiteSpace(v.Name))
            {
                errors.Add("a new variant needs a name");
            }
        }
        else if (MongoId.IsValidMongoId(v.ItemId ?? "") && !itemExists(v.ItemId!))
        {
            errors.Add($"itemId {v.ItemId} is not in the database (a new variant needs cloneFrom)");
        }

        var look = v.Look ?? new VariantLook();
        if (!string.IsNullOrEmpty(look.Cigarette) && !CigaretteLooks.Contains(look.Cigarette, StringComparer.OrdinalIgnoreCase))
        {
            errors.Add($"look.cigarette '{look.Cigarette}' must be one of {string.Join(", ", CigaretteLooks)}");
        }

        if (!string.IsNullOrEmpty(look.PackTint) && !TintPattern.IsMatch(look.PackTint))
        {
            errors.Add($"look.packTint '{look.PackTint}' must look like #RRGGBB");
        }

        foreach (var (field, file) in new[]
                 {
                     ("packTexture", look.PackTexture), ("packNormal", look.PackNormal), ("paperTexture", look.PaperTexture),
                     ("filterTexture", look.FilterTexture), ("filterEndTexture", look.FilterEndTexture),
                 })
        {
            if (!string.IsNullOrEmpty(file) && !IsArtFile(file))
            {
                errors.Add($"look.{field} '{file}' must be a .png or .jpg file name inside BepInEx/plugins/Smoker/art");
            }
        }

        if (!string.IsNullOrEmpty(look.BandColor) && !TintPattern.IsMatch(look.BandColor))
        {
            errors.Add($"look.bandColor '{look.BandColor}' must look like #RRGGBB");
        }

        if (!string.IsNullOrEmpty(look.PackLayout) && !PackLayouts.Contains(look.PackLayout, StringComparer.OrdinalIgnoreCase))
        {
            errors.Add($"look.packLayout '{look.PackLayout}' must be one of {string.Join(", ", PackLayouts)}");
        }
        else if (string.Equals(look.PackLayout, "faces", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(look.PackTexture))
        {
            errors.Add("look.packLayout 'faces' needs a look.packTexture drawn on the faces template");
        }

        if (look.PackGloss is not null && (!double.IsFinite(look.PackGloss.Value) || look.PackGloss < 0 || look.PackGloss > 1))
        {
            errors.Add("look.packGloss must be 0-1");
        }

        var g = v.Gameplay ?? new VariantGameplay();
        if (g.Cigarettes is < 1 or > 100)
        {
            errors.Add("gameplay.cigarettes must be 1-100");
        }

        if (g.SmokeSeconds is not null && (!double.IsFinite(g.SmokeSeconds.Value) || g.SmokeSeconds <= 0 || g.SmokeSeconds > 600))
        {
            errors.Add("gameplay.smokeSeconds must be above 0 and at most 600");
        }

        if (!double.IsFinite(g.Nicotine) || g.Nicotine < 0 || g.Nicotine > 3)
        {
            errors.Add("gameplay.nicotine must be 0-3 (1 = a standard cigarette)");
        }

        if (!config.EffectProfiles.ContainsKey(g.EffectProfile ?? ""))
        {
            errors.Add($"gameplay.effectProfile '{g.EffectProfile}' is not in effectProfiles ({string.Join(", ", config.EffectProfiles.Keys)})");
        }

        var loot = v.Loot ?? new VariantLoot();
        if (!double.IsFinite(loot.Rarity) || loot.Rarity < 0 || loot.Rarity > 10)
        {
            errors.Add("loot.rarity must be 0-10 (relative to the base pack)");
        }

        if (v.Trade is { } t && !string.IsNullOrEmpty(t.Trader))
        {
            if (TraderId(t.Trader) == null)
            {
                errors.Add($"trade.trader '{t.Trader}' is not a known trader name or id");
            }

            if (!double.IsFinite(t.Price) || t.Price <= 0)
            {
                errors.Add("trade.price must be above 0");
            }

            if (!CurrencyIds.ContainsKey(t.Currency ?? ""))
            {
                errors.Add("trade.currency must be RUB, USD or EUR");
            }

            if (t.LoyaltyLevel is < 1 or > 4)
            {
                errors.Add("trade.loyaltyLevel must be 1-4");
            }

            if (t.Stock < 0)
            {
                errors.Add("trade.stock must be 0 (unlimited) or more");
            }
        }

        return errors;
    }

    public static string? TraderId(string name) =>
        TraderIds.TryGetValue(name, out var id) ? id : MongoId.IsValidMongoId(name) ? name : null;

    public static string LookOf(VariantConfig v) =>
        !string.IsNullOrEmpty(v.Look?.Cigarette) ? CigaretteLooks.First(l => l.Equals(v.Look.Cigarette, StringComparison.OrdinalIgnoreCase))
        : VanillaLooks.TryGetValue(v.CloneFrom ?? v.ItemId, out var look) ? look : "Generic";

    /// <summary>A stable id derived from text (the same every server start): trader offers keep their ids across restarts.</summary>
    public static string StableId(string text)
    {
        var hash = MD5.HashData(Encoding.UTF8.GetBytes("smoker:" + text));
        return Convert.ToHexString(hash, 0, 12).ToLowerInvariant();
    }
}
