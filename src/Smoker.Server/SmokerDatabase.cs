using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Modding.Custom;
using SPTarkov.Common.Models.Logging;

namespace Smoker.Server;

/// <summary>Turns every valid variant into a smokable pack: new variants are cloned from their base pack first (items must
/// be added during Preload, before the database cutoff). An invalid variant is skipped with a message saying what to fix;
/// the others still load.</summary>
[Injectable(InjectionType.Singleton, TypePriority = OnLoadOrder.Preload + 80100)]
public sealed class SmokerDatabase(
    SmokerContext context,
    TemplateTable templates,
    GlobalTable globals,
    LocaleTable locales,
    LocationTable locations,
    TradersTable traders,
    BotTable bots,
    CustomItemService customItems,
    ISptLogger<SmokerDatabase> logger) : IOnLoad
{
    private const string FoodParent = "5448e8d04bdc2ddf718b4569";

    /// <summary>The variants in use (after validation), in config order; the client gets these.</summary>
    public List<ResolvedVariant> Resolved { get; } = [];

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        if (context.ConfigError != null)
        {
            logger.Warning($"[Smoker] {context.ConfigError}");
        }
        else if (context.ConfigCreated)
        {
            logger.Info($"[Smoker] Wrote default config to {System.IO.Path.Combine(context.ModDirectory, "config.json")}");
        }
        else if (context.ConfigUpgraded)
        {
            logger.Info("[Smoker] Added new options to config.json (your values are kept).");
        }

        foreach (var error in context.FileErrors)
        {
            logger.Warning($"[Smoker] Variant file skipped: {error}.");
        }

        var config = context.Config;
        if (!config.Enabled)
        {
            logger.Info("[Smoker] Disabled in config.json.");
            return Task.CompletedTask;
        }

        RegisterBuffSets(config);

        var seenIds = new HashSet<string>();
        var seenItems = new HashSet<string>();
        var used = new List<VariantConfig>();
        foreach (var (source, v) in AllVariants(config))
        {
            if (v == null || !v.Enabled)
            {
                continue;
            }

            List<string> errors;
            try
            {
                errors = Variants.Validate(v, config, Exists, seenIds, seenItems);
            }
            catch (Exception ex)
            {
                errors = [$"could not be checked: {ex.Message}"];
            }

            if (errors.Count > 0)
            {
                logger.Warning($"[Smoker] Variant '{v.Id}' ({source}) skipped: {string.Join("; ", errors)}.");
                continue;
            }

            try
            {
                if (!string.IsNullOrEmpty(v.CloneFrom) && !Clone(v))
                {
                    continue;
                }

                var n = v.Gameplay?.Cigarettes ?? config.Packs.Cigarettes;
                if (!ConvertPack(v, v.ItemId, n, config.Packs))
                {
                    continue;
                }

                ApplyStats(v.ItemId, v.Item);
                var buffSet = BuffSetOf(config, v);
                used.Add(v);
                Resolved.Add(Resolve(v, v.ItemId, "pack", buffSet));

                if (Single(v) is { } single && CloneSingle(v, single, n) && ConvertPack(v, single.ItemId, 1, config.Packs))
                {
                    ApplyStats(single.ItemId, single.Item);
                    Resolved.Add(Resolve(v, single.ItemId, "cigarette", buffSet));
                }
            }
            catch (Exception ex)
            {
                logger.Warning($"[Smoker] Variant '{v.Id}' ({source}) skipped: {ex.Message}");
            }
        }

        if (config.Packs.Describe)
        {
            RegisterDescriptions(config, used);
        }

        foreach (var v in used.Where(v => !string.IsNullOrEmpty(v.CloneFrom)))
        {
            if (v.Retired)
            {
                logger.Info($"[Smoker] Variant '{v.Id}' is retired: its items stay registered but no longer spawn or sell.");
                continue;
            }

            AddLoot(v, v.ItemId, v.Loot ?? new VariantLoot());
            AddTrade(v, v.ItemId, v.Trade, "offer");
            if (Single(v) is { } single && Exists(single.ItemId))
            {
                AddLoot(v, single.ItemId, single.Loot ?? new VariantLoot { Rarity = 0 });
                AddTrade(v, single.ItemId, single.Trade, "offer");
            }

            if (v.Dev is { TestOffer: true } dev)
            {
                var test = new VariantTrade { Trader = dev.Trader, Price = 1, Currency = "RUB", LoyaltyLevel = 1, Stock = 0 };
                AddTrade(v, v.ItemId, test, "devoffer");
                if (Single(v) is { } s && Exists(s.ItemId))
                {
                    AddTrade(v, s.ItemId, test, "devoffer");
                }

                logger.Warning($"[Smoker] TEST OFFER on: '{v.Id}' is sold for 1 rouble at {dev.Trader} (variant dev.testOffer). Turn it off for a release.");
            }
        }

        var news = used.Count(v => !string.IsNullOrEmpty(v.CloneFrom));
        var singles = Resolved.Count(r => r.Kind == "cigarette");
        logger.Success($"[Smoker] {used.Count} cigarette pack type(s) are now smokable ({news} new brand(s), {singles} single cigarette item(s)).");
        return Task.CompletedTask;
    }

    private bool Exists(string id) => MongoId.IsValidMongoId(id) && templates.Items.ContainsKey(new MongoId(id));

    private static VariantCigaretteItem? Single(VariantConfig v) =>
        v.CigaretteItem is { Enabled: true } single && !string.IsNullOrEmpty(v.CloneFrom) ? single : null;

    /// <summary>A variant's own buzz (gameplay.buffs) is registered under its own name; otherwise the profile's buff set.</summary>
    private string BuffSetOf(SmokerConfig config, VariantConfig v)
    {
        if (v.Gameplay?.Buffs is { Count: > 0 } own)
        {
            var name = "Buffs_Smoker_V_" + v.Id;
            config.BuffSets[name] = own;
            RegisterBuffSet(name, own);
            return name;
        }

        return config.EffectProfiles[v.Gameplay?.EffectProfile ?? "standard"].BuffSet;
    }

    private static ResolvedVariant Resolve(VariantConfig v, string itemId, string kind, string buffSet) => new()
    {
        Id = v.Id,
        VariantId = v.Id,
        Kind = kind,
        ItemId = itemId,
        Cloned = !string.IsNullOrEmpty(v.CloneFrom),
        Cigarette = Variants.LookOf(v),
        PackTexture = string.IsNullOrEmpty(v.Look?.PackTexture) ? null : v.Look.PackTexture,
        PackTint = string.IsNullOrEmpty(v.Look?.PackTint) ? null : v.Look.PackTint,
        TextureProperty = string.IsNullOrEmpty(v.Look?.TextureProperty) ? "_MainTex" : v.Look.TextureProperty,
        PackLayout = string.IsNullOrEmpty(v.Look?.PackLayout) ? "atlas" : v.Look.PackLayout.ToLowerInvariant(),
        PackNormal = string.IsNullOrEmpty(v.Look?.PackNormal) ? null : v.Look.PackNormal,
        PackGloss = v.Look?.PackGloss,
        PaperTexture = string.IsNullOrEmpty(v.Look?.PaperTexture) ? null : v.Look.PaperTexture,
        FilterTexture = string.IsNullOrEmpty(v.Look?.FilterTexture) ? null : v.Look.FilterTexture,
        FilterEndTexture = string.IsNullOrEmpty(v.Look?.FilterEndTexture) ? null : v.Look.FilterEndTexture,
        BandColor = string.IsNullOrEmpty(v.Look?.BandColor) ? null : v.Look.BandColor,
        Nicotine = v.Gameplay?.Nicotine ?? 1,
        BuffSet = buffSet,
        DurationScale = v.Gameplay?.DurationScale,
        RequireLighter = v.Gameplay?.RequireLighter,
    };

    /// <summary>config.json's variants, a plain variant for every legacy packs.ids entry no variant covers, then the variant
    /// files, each with where it came from for the log.</summary>
    private List<(string Source, VariantConfig Variant)> AllVariants(SmokerConfig config)
    {
        var list = (config.Variants ?? []).Select(v => ("config.json", v)).ToList();
        foreach (var id in config.Packs.Ids ?? [])
        {
            if (!list.Any(e => e.v != null && string.Equals(e.v.ItemId, id, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(("config.json packs.ids", new VariantConfig { Id = "pack-" + id, ItemId = id }));
            }
        }

        list.AddRange(context.FileVariants.Select(f => ("variants/" + f.File, f.Variant)));
        return list;
    }

    private bool Clone(VariantConfig v)
    {
        var baseId = new MongoId(v.CloneFrom!);
        var handbook = templates.Handbook.Items.FirstOrDefault(h => h.Id == baseId);
        var flea = v.Item?.FleaPrice ?? v.Trade?.FleaPrice ?? (templates.Prices.TryGetValue(baseId, out var p) ? p : 0);
        return Create(v, v.ItemId, "smoker_" + v.Id, handbook?.ParentId, v.Item?.HandbookPrice ?? v.Trade?.HandbookPrice ?? handbook?.Price, flea,
            v.Name!, v.ShortName, v.Description);
    }

    /// <summary>The single cigarette: the base pack's item again (its model is redrawn as a cigarette by the client), one
    /// cigarette's resource, worth a pack's share unless its own prices are set.</summary>
    private bool CloneSingle(VariantConfig v, VariantCigaretteItem single, int perPack)
    {
        var baseId = new MongoId(v.CloneFrom!);
        var handbook = templates.Handbook.Items.FirstOrDefault(h => h.Id == baseId);
        var packPrice = v.Item?.HandbookPrice ?? v.Trade?.HandbookPrice ?? handbook?.Price ?? 0;
        var packFlea = v.Item?.FleaPrice ?? v.Trade?.FleaPrice ?? (templates.Prices.TryGetValue(baseId, out var p) ? p : 0);
        var share = Math.Max(1, perPack);
        return Create(v, single.ItemId, "smoker_" + v.Id + "_cigarette", handbook?.ParentId,
            single.Item?.HandbookPrice ?? Math.Max(1, Math.Round(packPrice / share)), single.Item?.FleaPrice ?? Math.Max(1, Math.Round(packFlea / share)),
            single.Name!, single.ShortName, single.Description);
    }

    private bool Create(VariantConfig v, string itemId, string internalName, MongoId? handbookParent, double? handbookPrice, double flea,
        string name, string? shortName, string? description)
    {
        var result = customItems.CreateItemFromClone(new NewItemFromCloneDetails
        {
            ItemTplToClone = new MongoId(v.CloneFrom!),
            ParentId = new MongoId(FoodParent),
            NewId = new MongoId(itemId),
            NewItemName = internalName,
            HandbookParentId = handbookParent,
            HandbookPriceRoubles = handbookPrice,
            AddToHandbook = handbookParent != null,
            FleaPriceRoubles = flea,
            AddToFleaPriceDb = flea > 0,
            AddToWeaponShelf = false,
            Locales = new Dictionary<string, LocaleDetails>
            {
                ["en"] = new() { Name = name, ShortName = string.IsNullOrEmpty(shortName) ? name : shortName, Description = description ?? "" },
            },
        });

        if (result.Success != true)
        {
            logger.Warning($"[Smoker] Variant '{v.Id}': could not create item {itemId} ({string.Join("; ", result.Errors ?? [])}).");
            return false;
        }

        return true;
    }

    private void ApplyStats(string itemId, VariantItemStats? stats)
    {
        if (stats == null || !templates.Items.TryGetValue(new MongoId(itemId), out var item) || item.Properties == null)
        {
            return;
        }

        var p = item.Properties;
        if (stats.Weight is { } w)
        {
            p.Weight = w;
        }

        if (stats.Width is { } width)
        {
            p.Width = width;
        }

        if (stats.Height is { } height)
        {
            p.Height = height;
        }

        if (stats.CanSellOnFlea is { } flea)
        {
            p.CanSellOnRagfair = flea;
        }
    }

    private bool ConvertPack(VariantConfig v, string itemId, int n, PackConfig packs)
    {
        if (!templates.Items.TryGetValue(new MongoId(itemId), out var item) || item.Properties == null)
        {
            logger.Warning($"[Smoker] Variant '{v.Id}' skipped: item {itemId} not found.");
            return false;
        }

        var g = v.Gameplay ?? new VariantGameplay();
        var p = item.Properties;
        var seconds = (g.SmokeSeconds ?? packs.SmokeSeconds) * (g.DurationScale ?? 1);
        var pain = g.PainReliefSeconds ?? packs.PainReliefSeconds;
        item.Parent = new MongoId(FoodParent);
        p.MaxResource = n;
        p.StackMaxSize = 1;
        p.FoodEffectType = "afterUse";
        p.UsePrefab = new Prefab { Path = packs.UsePrefab, Rcid = "" };
        p.ItemSound = packs.ItemSound;
        p.StimulatorBuffs = "";

        p.FoodUseTime = seconds * n;
        p.EffectsHealth = new Dictionary<HealthFactor, EffectsHealthProperties>
        {
            [HealthFactor.Energy] = new() { Value = (g.EnergyPerCigarette ?? packs.EnergyPerCigarette) * n },
            [HealthFactor.Hydration] = new() { Value = (g.HydrationPerCigarette ?? packs.HydrationPerCigarette) * n },
        };
        p.EffectsDamage = pain > 0
            ? new Dictionary<DamageEffectType, EffectsDamageProperties> { [DamageEffectType.Pain] = new() { Delay = 0, Duration = pain * n } }
            : new Dictionary<DamageEffectType, EffectsDamageProperties>();

        return true;
    }

    /// <summary>Map filter: the database folder names (factory4_day) and LocationTable's property names (Factory4Day) agree once
    /// underscores are dropped and case ignored.</summary>
    private static string MapKey(string name) => name.Replace("_", "").ToLowerInvariant();

    /// <summary>The item spawns wherever its base pack can, at rarity x the base pack's weight at that spot (the base pack's
    /// own entries are not changed), on the maps and in the container types the loot settings allow. Safe to run again:
    /// a spot that already lists the item is left alone, so the weights never multiply.</summary>
    private void AddLoot(VariantConfig v, string itemId, VariantLoot loot)
    {
        var baseId = new MongoId(v.CloneFrom!);
        var newId = new MongoId(itemId);
        var rarity = loot.Rarity;
        var looseRarity = loot.LooseLootRarity ?? loot.Rarity;
        var maps = loot.Maps is { Count: > 0 } m ? new HashSet<string>(m.Select(MapKey)) : null;
        var containers = loot.ContainerTypes is { Count: > 0 } c ? new HashSet<string>(c, StringComparer.OrdinalIgnoreCase) : null;
        if (rarity > 0 || looseRarity > 0)
        {
            foreach (var (name, location) in locations.GetDictionary())
            {
                if (location == null || (maps != null && !maps.Contains(MapKey(name))))
                {
                    continue;
                }

                if (loot.Containers && rarity > 0 && location.StaticLoot != null)
                {
                    location.StaticLoot.AddTransformer(data =>
                    {
                        if (data == null)
                        {
                            return data;
                        }

                        var count = 0;
                        foreach (var (container, details) in data)
                        {
                            if (containers != null && !containers.Contains(container.ToString()))
                            {
                                continue;
                            }

                            var list = details.ItemDistribution?.ToList();
                            var found = list?.FirstOrDefault(d => d.Tpl == baseId && d.RelativeProbability > 0);
                            if (list == null || found == null || list.Any(d => d.Tpl == newId))
                            {
                                continue;
                            }

                            list.Add(new ItemDistribution { Tpl = newId, RelativeProbability = (float)Math.Max(1, Math.Round(found.RelativeProbability!.Value * rarity)) });
                            details.ItemDistribution = list;
                            count++;
                        }

                        if (count > 0)
                        {
                            logger.Info($"[Smoker] Variant '{v.Id}': {itemId} can spawn in {count} container type(s) on {name}.");
                        }

                        return data;
                    });
                }

                if (loot.LooseLoot && looseRarity > 0 && location.LooseLoot != null)
                {
                    location.LooseLoot.AddTransformer(data =>
                    {
                        if (data?.Spawnpoints == null)
                        {
                            return data;
                        }

                        foreach (var spawnpoint in data.Spawnpoints)
                        {
                            var template = spawnpoint.Template;
                            var items = template?.Items?.ToList();
                            var source = items?.FirstOrDefault(i => i.Template == baseId && string.IsNullOrEmpty(i.ParentId));
                            if (template == null || items == null || source == null || items.Any(i => i.Template == newId) || spawnpoint.ItemDistribution == null)
                            {
                                continue;
                            }

                            var distribution = spawnpoint.ItemDistribution.ToList();
                            var weight = distribution.FirstOrDefault(d => d.ComposedKey?.Key == source.ComposedKey)?.RelativeProbability;
                            if (weight is not > 0)
                            {
                                continue;
                            }

                            var key = Variants.StableId($"{name}|{template.Id}|{itemId}");
                            items.Add(source with { Id = new MongoId(Variants.StableId("item|" + key)), Template = newId, ComposedKey = key });
                            distribution.Add(new LooseLootItemDistribution
                            {
                                ComposedKey = new ComposedKey { Key = key },
                                RelativeProbability = Math.Max(1, Math.Round(weight.Value * looseRarity)),
                            });
                            template.Items = items;
                            spawnpoint.ItemDistribution = distribution;
                        }

                        return data;
                    });
                }
            }
        }

        AddBots(v, baseId, newId, loot.Bots);
    }

    /// <summary>Bots carry it where they carry the base pack: in the same slot pools of the chosen bot types, at rarity x the
    /// base pack's weight there. A pool that already lists it is left alone.</summary>
    private void AddBots(VariantConfig v, MongoId baseId, MongoId newId, VariantBots? settings)
    {
        if (settings is not { Enabled: true } || bots?.Types == null)
        {
            return;
        }

        var types = settings.Types is { Count: > 0 } t ? new HashSet<string>(t, StringComparer.OrdinalIgnoreCase) : null;
        var slots = settings.Slots is { Count: > 0 } s ? settings.Slots : ["Pockets", "Backpack", "TacticalVest"];
        var added = 0;
        foreach (var (name, bot) in bots.Types)
        {
            if (bot?.BotInventory?.Items == null || (types != null && !types.Contains(name)))
            {
                continue;
            }

            var pools = bot.BotInventory.Items;
            foreach (var slot in slots)
            {
                var pool = slot switch
                {
                    "Pockets" => pools.Pockets,
                    "Backpack" => pools.Backpack,
                    "TacticalVest" => pools.TacticalVest,
                    "SecuredContainer" => pools.SecuredContainer,
                    _ => null,
                };
                if (pool == null || pool.ContainsKey(newId) || !pool.TryGetValue(baseId, out var weight) || weight <= 0)
                {
                    continue;
                }

                pool[newId] = Math.Max(1, Math.Round(weight * settings.Rarity));
                added++;
            }
        }

        logger.Info(added == 0
            ? $"[Smoker] Variant '{v.Id}': no chosen bot type carries its base pack in the chosen slots, so no bot carries {newId}."
            : $"[Smoker] Variant '{v.Id}': {newId} added to {added} bot inventory pool(s).");
    }

    private void AddTrade(VariantConfig v, string itemId, VariantTrade? t, string kind)
    {
        if (t == null || string.IsNullOrEmpty(t.Trader))
        {
            return;
        }

        var traderId = Variants.TraderId(t.Trader)!;
        var trader = traders.GetTrader(new MongoId(traderId));
        if (trader?.Assort == null)
        {
            logger.Warning($"[Smoker] Variant '{v.Id}': trader {t.Trader} not found, {itemId} not sold there.");
            return;
        }

        var offerId = new MongoId(Variants.StableId($"{kind}|{traderId}|{itemId}"));
        var assort = trader.Assort;
        assort.Items ??= [];
        if (assort.Items.Any(i => i.Id == offerId))
        {
            return;
        }

        var upd = new Upd { UnlimitedCount = t.Stock == 0, StackObjectsCount = t.Stock == 0 ? 999999 : t.Stock };
        if (t.BuyLimit > 0)
        {
            upd.BuyRestrictionMax = t.BuyLimit;
            upd.BuyRestrictionCurrent = 0;
        }

        assort.Items.Add(new Item
        {
            Id = offerId,
            Template = new MongoId(itemId),
            ParentId = "hideout",
            SlotId = "hideout",
            Upd = upd,
        });
        assort.BarterScheme ??= new Dictionary<MongoId, List<List<BarterScheme>>>();
        assort.BarterScheme[offerId] = [[new BarterScheme { Count = t.Price, Template = new MongoId(Variants.CurrencyIds[t.Currency]) }]];
        assort.LoyalLevelItems ??= new Dictionary<MongoId, int>();
        assort.LoyalLevelItems[offerId] = t.LoyaltyLevel;
    }

    private void RegisterDescriptions(SmokerConfig config, List<VariantConfig> used)
    {
        var details = new Dictionary<string, string>();
        foreach (var v in used)
        {
            details[v.ItemId] = Details(config, v, false);
            if (Single(v) is { } single && Exists(single.ItemId))
            {
                details[single.ItemId] = Details(config, v, true);
            }
        }

        foreach (var language in locales.Global.Values)
        {
            language.AddTransformer(strings =>
            {
                if (strings == null)
                {
                    return strings;
                }

                foreach (var (id, text) in details)
                {
                    var key = $"{id} Description";
                    var flavour = strings.TryGetValue(key, out var original) ? original?.Trim() : null;
                    strings[key] = string.IsNullOrEmpty(flavour) ? text : $"{flavour}\n\n{text}";
                }

                return strings;
            });
        }
    }

    private static string Details(SmokerConfig config, VariantConfig v, bool single)
    {
        var packs = config.Packs;
        var g = v.Gameplay ?? new VariantGameplay();
        var n = g.Cigarettes ?? packs.Cigarettes;
        var nicotine = g.Nicotine;
        var energy = g.EnergyPerCigarette ?? packs.EnergyPerCigarette;
        var hydration = g.HydrationPerCigarette ?? packs.HydrationPerCigarette;
        var pain = g.PainReliefSeconds ?? packs.PainReliefSeconds;
        var scale = g.DurationScale ?? 1;
        var length = Math.Abs(scale - 1) < 0.01 ? "" : scale < 1 ? $" It burns {Number((1 - scale) * 100)}% faster than most." : $" It burns {Number((scale - 1) * 100)}% slower than most.";
        var lines = new List<string>
        {
            (single ? "Smokable: a single cigarette." : $"Smokable: {n} cigarettes per pack, one per use. The stats listed are for one cigarette.") + length,
            $"Per cigarette: {Signed(energy)} energy, {Signed(hydration)} hydration" +
            (pain > 0 ? $", {Number(pain)} s of pain relief." : "."),
        };

        if (Math.Abs(nicotine - 1) > 0.01)
        {
            lines.Add(nicotine < 1 ? $"Lighter: {Number(nicotine * 100)}% of the nicotine of a standard cigarette." :
                $"Stronger: {Number(nicotine * 100)}% of the nicotine of a standard cigarette (the habit builds faster).");
        }

        lines.Add("Takes the edge off: ends hand tremor and tunnel vision, and shortens concussion, stuns and the side effects of " +
                  "stimulants and alcohol. Positive effects you already have last longer. Chain smoking works less.");

        if (g.RequireLighter ?? packs.RequireLighter)
        {
            lines.Insert(1, "Needs a lighter or matches in your gear.");
        }

        var set = g.Buffs is { Count: > 0 } ? "Buffs_Smoker_V_" + v.Id
            : config.EffectProfiles.TryGetValue(g.EffectProfile ?? "standard", out var profile) ? profile.BuffSet : config.Relief.CalmBuffSet;
        if (config.BuffSets.TryGetValue(set, out var rush) && rush.Count > 0)
        {
            var now = rush.Where(b => b.Delay <= 1).ToList();
            var comedown = rush.Where(b => b.Delay > 1).ToList();
            if (now.Count > 0)
            {
                lines.Add($"Buzzed for {Time(now.Max(b => b.Duration))}: {string.Join(", ", now.Select(Describe).Where(p => p != null))}.");
            }

            if (comedown.Count > 0)
            {
                lines.Add($"Then a {Time(comedown.Max(b => b.Duration))} comedown: {string.Join(", ", comedown.Select(Describe).Where(p => p != null))}.");
            }

            lines.Add($"The buzz doesn't stack: another cigarette within {Time(rush.Max(b => b.Delay + b.Duration) - 1)} only takes the edge off.");
        }

        lines.Add("Addictive: every cigarette brings the next craving sooner. Go too long without one and withdrawal sets in " +
                  "(restlessness, shakes, headaches) and keeps getting worse until you smoke. Stay off them and the habit slowly fades.");
        return string.Join("\n", lines);
    }

    private static string? Describe(BuffConfig buff) => buff.BuffType switch
    {
        "HealthRate" when buff.Value > 0 => $"heals {Number(buff.Value * buff.Duration)} HP over {Time(buff.Duration)}",
        "HealthRate" => $"{Signed(buff.Value * buff.Duration)} HP over {Time(buff.Duration)}",
        "EnergyRate" => $"{Signed(buff.Value * buff.Duration)} energy",
        "HydrationRate" => $"{Signed(buff.Value * buff.Duration)} hydration",
        "SkillRate" => $"{Signed(buff.Value)} {SplitWords(buff.SkillName)}",
        "MaxStamina" => $"{Signed(buff.Value)} max stamina",
        "StaminaRate" => $"{Signed(buff.Value)} stamina recovery",
        _ => null,
    };

    private static string Time(double seconds) => seconds >= 60 && seconds % 60 == 0 ? $"{Number(seconds / 60)} min" : $"{Number(seconds)} s";

    private static string Signed(double value) => (value > 0 ? "+" : "") + Number(value);

    private static string Number(double value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    private static string SplitWords(string name) => System.Text.RegularExpressions.Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");

    private void RegisterBuffSets(SmokerConfig config)
    {
        foreach (var (name, entries) in config.BuffSets)
        {
            RegisterBuffSet(name, entries);
        }
    }

    private void RegisterBuffSet(string name, List<BuffConfig> entries)
    {
        var buffs = globals.Configuration.Health.Effects.Stimulator.Buffs;
        buffs[name] = entries.Select(b => new Buff
            {
                BuffType = b.BuffType,
                Chance = b.Chance,
                Delay = b.Delay,
                Duration = b.Duration,
                Value = b.Value,
                AbsoluteValue = b.AbsoluteValue,
                SkillName = b.SkillName ?? "",
                AppliesTo = b.AppliesTo ?? [],
            }).ToList();
    }
}
