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

    /// <summary>Optional item stats of the pack (weight, size, value, flea): empty keeps the base pack's.</summary>
    public VariantItemStats? Item { get; set; }

    /// <summary>Optional single cigarette of this variant: its own item (one cigarette, smoked the same way as the pack's,
    /// with the same look and effects), with its own loot and trade settings. Cloned from the base pack like the pack.</summary>
    public VariantCigaretteItem? CigaretteItem { get; set; }

    /// <summary>Retired: the items stay registered (profiles that hold them keep working) but no longer spawn, sell or
    /// appear on bots. The safe way to take a variant out of the game.</summary>
    public bool Retired { get; set; }

    /// <summary>Development only: sells the pack and its cigarette for 1 rouble at a trader, apart from the normal trade
    /// settings, so the variant can be tested without searching raids. Smoker logs a warning while it is on.</summary>
    public VariantDev? Dev { get; set; }

    /// <summary>Metadata an authoring tool may write (project id, versions, files). Not read by the server.</summary>
    public System.Text.Json.JsonElement? Creator { get; set; }
}

public sealed class VariantItemStats
{
    /// <summary>kg; the vanilla packs weigh 0.02 (packs) and nothing is lighter than 0.001.</summary>
    public double? Weight { get; set; }

    /// <summary>Inventory cells (1-3). The model is not resized: a bigger cell only takes more room.</summary>
    public int? Width { get; set; }
    public int? Height { get; set; }

    /// <summary>Roubles. Empty: the base pack's (a single cigarette: the pack's divided by its cigarettes).</summary>
    public double? HandbookPrice { get; set; }
    public double? FleaPrice { get; set; }

    /// <summary>Whether players may list it on the flea market. Empty: the base pack's (true).</summary>
    public bool? CanSellOnFlea { get; set; }
}

public sealed class VariantCigaretteItem
{
    public bool Enabled { get; set; } = true;

    /// <summary>The single cigarette's own item template id (24 hex, unused), fixed like the pack's.</summary>
    public string ItemId { get; set; } = "";

    public string? Name { get; set; }
    public string? ShortName { get; set; }
    public string? Description { get; set; }

    public VariantItemStats? Item { get; set; }

    /// <summary>Where single cigarettes spawn (relative to the base pack, like the pack's loot). Default: nowhere.</summary>
    public VariantLoot Loot { get; set; } = new() { Rarity = 0 };

    public VariantTrade? Trade { get; set; }
}

public sealed class VariantDev
{
    public bool TestOffer { get; set; }

    public string Trader { get; set; } = "therapist";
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

    /// <summary>Optional buzz of this variant's own (replaces the profile's buff set): registered as Buffs_Smoker_V_&lt;id&gt;.
    /// Supported types: <see cref="Variants.BuffTypes"/>.</summary>
    public List<BuffConfig>? Buffs { get; set; }

    /// <summary>Multiplies the smoke's length, whichever sets it (the client's 'Smoke duration' or smokeSeconds): 0.8 burns
    /// 20% faster. The burn-down follows the length, so this is also the burn rate.</summary>
    public double? DurationScale { get; set; }

    /// <summary>Overrides packs.requireLighter for this variant.</summary>
    public bool? RequireLighter { get; set; }

    /// <summary>Per cigarette, overriding the shared packs values.</summary>
    public double? EnergyPerCigarette { get; set; }
    public double? HydrationPerCigarette { get; set; }
    public double? PainReliefSeconds { get; set; }
}

public sealed class VariantLoot
{
    /// <summary>New variants: how often it spawns, relative to its base pack (0.25 = a quarter as often, 0 = never). It is
    /// added wherever the base pack can spawn; the base pack's own chances are left alone.</summary>
    public double Rarity { get; set; } = 1;

    public bool Containers { get; set; } = true;
    public bool LooseLoot { get; set; } = true;

    /// <summary>Loose-loot rarity, relative to the base pack at the same spawn point. Empty: <see cref="Rarity"/>.</summary>
    public double? LooseLootRarity { get; set; }

    /// <summary>Maps it may spawn on (database folder names: bigmap, factory4_day, woods...). Empty: every map.</summary>
    public List<string>? Maps { get; set; }

    /// <summary>Container template ids it may spawn in (filing cabinet, jacket...). Empty: every container the base pack
    /// spawns in.</summary>
    public List<string>? ContainerTypes { get; set; }

    /// <summary>Bot inventories (off by default).</summary>
    public VariantBots? Bots { get; set; }
}

public sealed class VariantBots
{
    public bool Enabled { get; set; }

    /// <summary>Relative to the base pack's weight in the same bot's same slot pool.</summary>
    public double Rarity { get; set; } = 0.25;

    /// <summary>Bot types (bots/types file names: assault, bossknight...). Empty: every type that carries the base pack.</summary>
    public List<string>? Types { get; set; }

    /// <summary>Pools: Pockets, Backpack, TacticalVest, SecuredContainer. Only pools that hold the base pack get it.</summary>
    public List<string> Slots { get; set; } = ["Pockets", "Backpack", "TacticalVest"];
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

    /// <summary>Most a player may buy per restock (0 = no limit). Restock timing is the trader's own, for all its goods.</summary>
    public int BuyLimit { get; set; }

    /// <summary>Old place for the prices: prefer item.handbookPrice / item.fleaPrice. Roubles. Empty: the base pack's.</summary>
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

    /// <summary>The variant this item belongs to (pack and single cigarette share it).</summary>
    public string VariantId { get; set; } = "";

    /// <summary>"pack" or "cigarette" (a single cigarette: drawn as a cigarette, one smoke).</summary>
    public string Kind { get; set; } = "pack";

    public double? DurationScale { get; set; }
    public bool? RequireLighter { get; set; }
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

        if (g.DurationScale is not null && (!double.IsFinite(g.DurationScale.Value) || g.DurationScale < 0.25 || g.DurationScale > 4))
        {
            errors.Add("gameplay.durationScale must be 0.25-4 (1 = the normal length)");
        }

        foreach (var (field, value, max) in new[]
                 {
                     ("energyPerCigarette", g.EnergyPerCigarette, 20.0), ("hydrationPerCigarette", g.HydrationPerCigarette, 20.0),
                 })
        {
            if (value is not null && (!double.IsFinite(value.Value) || Math.Abs(value.Value) > max))
            {
                errors.Add($"gameplay.{field} must be between -{max} and {max}");
            }
        }

        if (g.PainReliefSeconds is not null && (!double.IsFinite(g.PainReliefSeconds.Value) || g.PainReliefSeconds < 0 || g.PainReliefSeconds > 1800))
        {
            errors.Add("gameplay.painReliefSeconds must be 0-1800");
        }

        if (g.Buffs != null)
        {
            for (var i = 0; i < g.Buffs.Count; i++)
            {
                var b = g.Buffs[i];
                var at = $"gameplay.buffs[{i}]";
                if (b == null)
                {
                    errors.Add($"{at} is empty");
                    continue;
                }

                if (!BuffTypes.Contains(b.BuffType ?? ""))
                {
                    errors.Add($"{at}.buffType '{b.BuffType}' must be one of {string.Join(", ", BuffTypes)}");
                }
                else if (b.BuffType == "SkillRate" && !Skills.Contains(b.SkillName ?? ""))
                {
                    errors.Add($"{at}.skillName '{b.SkillName}' must be one of {string.Join(", ", Skills)}");
                }

                if (!double.IsFinite(b.Duration) || b.Duration < 1 || b.Duration > 3600)
                {
                    errors.Add($"{at}.duration must be 1-3600 seconds");
                }

                if (!double.IsFinite(b.Delay) || b.Delay < 0 || b.Delay > 3600)
                {
                    errors.Add($"{at}.delay must be 0-3600 seconds");
                }

                if (!double.IsFinite(b.Value) || Math.Abs(b.Value) > 100)
                {
                    errors.Add($"{at}.value must be between -100 and 100");
                }

                if (!double.IsFinite(b.Chance) || b.Chance <= 0 || b.Chance > 1)
                {
                    errors.Add($"{at}.chance must be above 0 and at most 1");
                }
            }
        }

        CheckLoot(v.Loot ?? new VariantLoot(), "loot", errors);
        CheckTrade(v.Trade, "trade", errors);
        CheckStats(v.Item, "item", errors);

        if (v.CigaretteItem is { Enabled: true } single)
        {
            if (!cloned)
            {
                errors.Add("cigaretteItem needs a new variant (one with cloneFrom)");
            }

            if (!MongoId.IsValidMongoId(single.ItemId ?? ""))
            {
                errors.Add($"cigaretteItem.itemId '{single.ItemId}' is not a 24-character hex id");
            }
            else if (itemExists(single.ItemId!))
            {
                errors.Add($"cigaretteItem.itemId {single.ItemId} already belongs to another item: pick a new, unused id");
            }
            else if (!seenItems.Add(single.ItemId!.ToLowerInvariant()))
            {
                errors.Add($"cigaretteItem.itemId {single.ItemId} is used by another variant or by this variant's pack");
            }

            if (string.IsNullOrWhiteSpace(single.Name))
            {
                errors.Add("cigaretteItem needs a name");
            }

            CheckLoot(single.Loot ?? new VariantLoot { Rarity = 0 }, "cigaretteItem.loot", errors);
            CheckTrade(single.Trade, "cigaretteItem.trade", errors);
            CheckStats(single.Item, "cigaretteItem.item", errors);
        }

        if (v.Dev is { TestOffer: true } dev && TraderId(dev.Trader ?? "") == null)
        {
            errors.Add($"dev.trader '{dev.Trader}' is not a known trader name or id");
        }

        return errors;
    }

    /// <summary>Buff types a variant's own buzz may use: the ones the item description can explain.</summary>
    public static readonly string[] BuffTypes = ["HealthRate", "EnergyRate", "HydrationRate", "SkillRate", "MaxStamina", "StaminaRate"];

    /// <summary>EFT skill names a SkillRate buff may raise or lower.</summary>
    public static readonly string[] Skills =
    [
        "Endurance", "Strength", "Vitality", "Health", "StressResistance", "Metabolism", "Immunity", "Perception", "Intellect",
        "Attention", "Charisma", "Memory", "Surgery", "AimDrills", "CovertMovement", "Search", "Throwing", "RecoilControl",
        "TroubleShooting", "LightVests", "HeavyVests", "WeaponTreatment", "Sniping", "ProneMovement", "FieldMedicine",
        "FirstAid", "HideoutManagement", "Crafting",
    ];

    public static readonly string[] BotSlots = ["Pockets", "Backpack", "TacticalVest", "SecuredContainer"];

    private static readonly Regex NamePattern = new("^[a-z0-9_]{1,40}$");

    private static void CheckLoot(VariantLoot loot, string at, List<string> errors)
    {
        if (!double.IsFinite(loot.Rarity) || loot.Rarity < 0 || loot.Rarity > 10)
        {
            errors.Add($"{at}.rarity must be 0-10 (relative to the base pack)");
        }

        if (loot.LooseLootRarity is { } loose && (!double.IsFinite(loose) || loose < 0 || loose > 10))
        {
            errors.Add($"{at}.looseLootRarity must be 0-10 (relative to the base pack)");
        }

        foreach (var map in loot.Maps ?? [])
        {
            if (!NamePattern.IsMatch(map ?? ""))
            {
                errors.Add($"{at}.maps entry '{map}' must be a map's database name (bigmap, woods, factory4_day...)");
            }
        }

        foreach (var container in loot.ContainerTypes ?? [])
        {
            if (!MongoId.IsValidMongoId(container ?? ""))
            {
                errors.Add($"{at}.containerTypes entry '{container}' must be a container's 24-character template id");
            }
        }

        if (loot.Bots is { Enabled: true } bots)
        {
            if (!double.IsFinite(bots.Rarity) || bots.Rarity <= 0 || bots.Rarity > 10)
            {
                errors.Add($"{at}.bots.rarity must be above 0 and at most 10 (relative to the base pack)");
            }

            foreach (var type in bots.Types ?? [])
            {
                if (!NamePattern.IsMatch(type ?? ""))
                {
                    errors.Add($"{at}.bots.types entry '{type}' must be a bot type's database name (assault, bossknight...)");
                }
            }

            foreach (var slot in bots.Slots ?? [])
            {
                if (!BotSlots.Contains(slot ?? ""))
                {
                    errors.Add($"{at}.bots.slots entry '{slot}' must be one of {string.Join(", ", BotSlots)}");
                }
            }
        }
    }

    private static void CheckTrade(VariantTrade? t, string at, List<string> errors)
    {
        if (t == null || string.IsNullOrEmpty(t.Trader))
        {
            return;
        }

        if (TraderId(t.Trader) == null)
        {
            errors.Add($"{at}.trader '{t.Trader}' is not a known trader name or id");
        }

        if (!double.IsFinite(t.Price) || t.Price <= 0)
        {
            errors.Add($"{at}.price must be above 0");
        }

        if (!CurrencyIds.ContainsKey(t.Currency ?? ""))
        {
            errors.Add($"{at}.currency must be RUB, USD or EUR");
        }

        if (t.LoyaltyLevel is < 1 or > 4)
        {
            errors.Add($"{at}.loyaltyLevel must be 1-4");
        }

        if (t.Stock < 0)
        {
            errors.Add($"{at}.stock must be 0 (unlimited) or more");
        }

        if (t.BuyLimit < 0)
        {
            errors.Add($"{at}.buyLimit must be 0 (no limit) or more");
        }
    }

    private static void CheckStats(VariantItemStats? s, string at, List<string> errors)
    {
        if (s == null)
        {
            return;
        }

        if (s.Weight is { } w && (!double.IsFinite(w) || w < 0.001 || w > 5))
        {
            errors.Add($"{at}.weight must be 0.001-5 kg");
        }

        if (s.Width is < 1 or > 3 || s.Height is < 1 or > 3)
        {
            errors.Add($"{at}.width and {at}.height must be 1-3 cells");
        }

        foreach (var (field, value) in new[] { ("handbookPrice", s.HandbookPrice), ("fleaPrice", s.FleaPrice) })
        {
            if (value is { } price && (!double.IsFinite(price) || price < 1 || price > 10_000_000))
            {
                errors.Add($"{at}.{field} must be 1-10000000 roubles");
            }
        }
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
