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

    /// <summary>Removed in 0.2.1 (single cigarettes are gone: packs only). Read only to say, once, that it is ignored.</summary>
    public System.Text.Json.JsonElement? CigaretteItem { get; set; }

    /// <summary>Retired: the items stay registered (profiles that hold them keep working) but no longer spawn, sell or
    /// appear on bots. The safe way to take a variant out of the game.</summary>
    public bool Retired { get; set; }

    /// <summary>Development only: sells the pack for 1 rouble at a trader, apart from the normal trade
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

    /// <summary>Roubles. Empty: the base pack's.</summary>
    public double? HandbookPrice { get; set; }
    public double? FleaPrice { get; set; }

    /// <summary>Whether players may list it on the flea market. Empty: the base pack's (true).</summary>
    public bool? CanSellOnFlea { get; set; }

    /// <summary>The colour behind the item in the inventory: <see cref="Variants.BackgroundColors"/> (violet is the streamer
    /// items'), or any colour as #RRGGBB (drawn by the client mod). Empty: the base pack's (blue).</summary>
    public string? BackgroundColor { get; set; }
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

    /// <summary>Optional cut tobacco in the unlit open end (PNG, a square; the disc inside it shows).</summary>
    public string? TobaccoTexture { get; set; }

    /// <summary>The paper, tipping and mouth end carry their gloss in their alpha (shiny print on matte paper). Off: alpha
    /// is ignored and each part has one gloss.</summary>
    public bool CigaretteGloss { get; set; }

    /// <summary>The pack is a box of cigars: "robusto" (the wooden box of 10), "robusto_wide" (the same cigars, a wide box of 20) or "panetela" (the travel case of 5). It is smoked with the
    /// cigar's own animations and its item model is that box. Empty: cigarettes.</summary>
    public string? Cigar { get; set; }

    /// <summary>Optional cigar and box art (PNG or JPG in the art folder), each on the layout of Smoker's own sheet for that cigar
    /// (CigarBoxDesign.Sides, CigarShape's rectangles), the gloss in its alpha. Empty: Smoker's own.</summary>
    public string? CigarLeafTexture { get; set; }

    /// <summary>The band, the foot and the cut head.</summary>
    public string? CigarTrimTexture { get; set; }

    /// <summary>Its normal map (tangent space, green up). Empty with a CigarTrimTexture: flat, as Smoker's has its own band embossed.</summary>
    public string? CigarTrimNormal { get; set; }
    public string? CigarBoxTexture { get; set; }

    /// <summary>As CigarTrimNormal, for the box.</summary>
    public string? CigarBoxNormal { get; set; }
}

public sealed class VariantGameplay
{
    /// <summary>Cigarettes per pack; empty: packs.cigarettes.</summary>
    public int? Cigarettes { get; set; }

    /// <summary>Seconds one cigarette lasts when the client's 'Smoke duration' is 0; empty: packs.smokeSeconds.</summary>
    public double? SmokeSeconds { get; set; }

    /// <summary>Multiplies the smoke's length, whichever sets it (the client's 'Smoke duration' or smokeSeconds): 0.8 burns
    /// 20% faster. The burn-down follows the length, so this is also the burn rate.</summary>
    public double? DurationScale { get; set; }

    /// <summary>Overrides packs.requireLighter for this variant.</summary>
    public bool? RequireLighter { get; set; }

    /// <summary>Per cigarette, overriding the shared packs values.</summary>
    public double? EnergyPerCigarette { get; set; }
    public double? HydrationPerCigarette { get; set; }
    public double? PainReliefSeconds { get; set; }

    /// <summary>Extra effects of a cigarette, given at its light-up (SmokeEffects): stimulator buffs, cures, slower energy drain. Empty: none.</summary>
    public List<VariantEffect>? Effects { get; set; }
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
    public string? TobaccoTexture { get; set; }
    public bool CigaretteGloss { get; set; }

    /// <summary>"robusto", "robusto_wide" or "panetela"; null: cigarettes.</summary>
    public string? Cigar { get; set; }
    public string? CigarLeafTexture { get; set; }
    public string? CigarTrimTexture { get; set; }
    public string? CigarTrimNormal { get; set; }
    public string? CigarBoxTexture { get; set; }
    public string? CigarBoxNormal { get; set; }

    /// <summary>#RRGGBB behind the item in the inventory; null: the game's own.</summary>
    public string? BackgroundColor { get; set; }

    /// <summary>The variant this item belongs to.</summary>
    public string VariantId { get; set; } = "";

    public double? DurationScale { get; set; }
    public bool? RequireLighter { get; set; }

    /// <summary>Slower energy drain after a lit cigarette (SmokeEffects energyDrain), done by the client: percent slower,
    /// seconds before it starts, seconds it lasts. Null: none.</summary>
    public double? EnergyDrainPercent { get; set; }
    public double? EnergyDrainDelay { get; set; }
    public double? EnergyDrainDuration { get; set; }
}

public static class Variants
{
    public static readonly string[] CigaretteLooks = ["Generic", "Apollo", "Malboro", "Wilston", "Strike"];

    /// <summary>The cigars there are animations for (the client's CigarBoxDesign).</summary>
    public static readonly string[] Cigars = ["robusto", "robusto_wide", "panetela"];

    /// <summary>The game's own item backgrounds (TaxonomyColor). Any other word would stop the client reading the item.</summary>
    public static readonly string[] BackgroundColors = ["default", "blue", "green", "yellow", "orange", "red", "violet", "grey", "black"];

    /// <summary>#RRGGBB.</summary>
    public static bool IsHexColor(string? s) => s is { Length: 7 } && s[0] == '#' && s.Skip(1).All(Uri.IsHexDigit);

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
                     ("tobaccoTexture", look.TobaccoTexture), ("cigarLeafTexture", look.CigarLeafTexture),
                     ("cigarTrimTexture", look.CigarTrimTexture), ("cigarTrimNormal", look.CigarTrimNormal),
                     ("cigarBoxTexture", look.CigarBoxTexture), ("cigarBoxNormal", look.CigarBoxNormal),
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

        if (!string.IsNullOrEmpty(look.Cigar))
        {
            if (!Cigars.Contains(look.Cigar, StringComparer.OrdinalIgnoreCase))
            {
                errors.Add($"look.cigar '{look.Cigar}' must be one of {string.Join(", ", Cigars)}");
            }
        }
        else if (new[] { look.CigarLeafTexture, look.CigarTrimTexture, look.CigarTrimNormal, look.CigarBoxTexture, look.CigarBoxNormal }
                 .Any(f => !string.IsNullOrEmpty(f)))
        {
            errors.Add($"look.cigar must say which cigar the cigar art is for ({string.Join(", ", Cigars)})");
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

        SmokeEffects.Validate(g.Effects, errors);

        CheckLoot(v.Loot ?? new VariantLoot(), "loot", errors);
        CheckTrade(v.Trade, "trade", errors);
        CheckStats(v.Item, "item", errors);

        if (v.Dev is { TestOffer: true } dev && TraderId(dev.Trader ?? "") == null)
        {
            errors.Add($"dev.trader '{dev.Trader}' is not a known trader name or id");
        }

        return errors;
    }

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

        if (!string.IsNullOrEmpty(s.BackgroundColor) && !BackgroundColors.Contains(s.BackgroundColor) && !IsHexColor(s.BackgroundColor))
        {
            errors.Add($"{at}.backgroundColor '{s.BackgroundColor}' is not one of {string.Join(", ", BackgroundColors)} or a #RRGGBB colour");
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
