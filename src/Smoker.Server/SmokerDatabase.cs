using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.DI;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Modding.Custom;
using SPTarkov.Common.Models.Logging;

namespace Smoker.Server;

/// <summary>Makes every valid variant a smokable pack at server start (PackItem), cloning new brands from their base pack
/// first (items must be added during Preload, before the database cutoff), then describes them (PackDescription),
/// and adds the new brands to loot, bots and traders. A variant that fails
/// validation is skipped with a message saying what to fix; the rest still load.</summary>
[Injectable(InjectionType.Singleton, TypePriority = OnLoadOrder.Preload + 80100)]
public sealed class SmokerDatabase(
    SmokerContext context,
    TemplateTable templates,
    LocaleTable locales,
    GlobalTable globals,
    LocationTable locations,
    TradersTable traders,
    BotTable bots,
    CustomItemService customItems,
    ISptLogger<SmokerDatabase> logger) : IOnLoad
{
    /// <summary>The variants in use (after validation), in config order; the client gets these.</summary>
    public List<ResolvedVariant> Resolved { get; } = [];

    public Task OnLoadAsync(CancellationToken cancellationToken)
    {
        foreach (var (warning, message) in context.Notes)
        {
            if (warning)
            {
                logger.Warning("[Smoker] " + message);
            }
            else
            {
                logger.Info("[Smoker] " + message);
            }
        }

        foreach (var error in context.FileErrors)
        {
            logger.Warning($"[Smoker] Variant file skipped: {error}.");
        }

        foreach (var (file, v) in context.FileVariants.Where(f => f.Variant.CigaretteItem.HasValue))
        {
            logger.Info($"[Smoker] {file}: single cigarettes were removed in 0.2.1, its cigaretteItem is ignored (the pack loads as usual).");
        }

        var config = context.Config;
        if (!config.Enabled)
        {
            logger.Info("[Smoker] Off (config.json enabled: false): packs stay as the game has them.");
            return Task.CompletedTask;
        }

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

                if (!templates.Items.TryGetValue(new MongoId(v.ItemId), out var item) || item.Properties == null)
                {
                    logger.Warning($"[Smoker] Variant '{v.Id}' ({source}) skipped: item {v.ItemId} not found.");
                    continue;
                }

                PackItem.MakeSmokable(item, v, config.Packs);
                RegisterBuffs(item, v);
                PackItem.ApplyStats(item, v.Item);
                used.Add(v);
                Resolved.Add(Resolve(v, v.ItemId));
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

        AllowInJunkbox(used);

        foreach (var v in used.Where(v => !string.IsNullOrEmpty(v.CloneFrom)))
        {
            if (v.Retired)
            {
                logger.Info($"[Smoker] Variant '{v.Id}' is retired: its items stay registered but no longer spawn or sell.");
                continue;
            }

            Try(v, "loot", () => AddLoot(v, v.ItemId, v.Loot ?? new VariantLoot()));
            Try(v, "trader offer", () => AddTrade(v, v.ItemId, v.Trade, "offer"));

            if (v.Dev is { TestOffer: true } dev)
            {
                var test = new VariantTrade { Trader = dev.Trader, Price = 1, Currency = "RUB", LoyaltyLevel = 1, Stock = 0 };
                Try(v, "test offer", () => AddTrade(v, v.ItemId, test, "devoffer"));

                logger.Warning($"[Smoker] TEST OFFER on: '{v.Id}' is sold for 1 rouble at {dev.Trader} (variant dev.testOffer). Turn it off for a release.");
            }
        }

        var news = used.Count(v => !string.IsNullOrEmpty(v.CloneFrom));
        logger.Success($"[Smoker] {used.Count} cigarette pack type(s) are now smokable ({news} new brand(s)).");
        return Task.CompletedTask;
    }

    /// <summary>One variant's loot or offer failing must not stop the others (or the server's start).</summary>
    private void Try(VariantConfig v, string what, Action add)
    {
        try
        {
            add();
        }
        catch (Exception ex)
        {
            logger.Warning($"[Smoker] Variant '{v.Id}': its {what} could not be added: {ex.Message}");
        }
    }

    private bool Exists(string id) => MongoId.IsValidMongoId(id) && templates.Items.ContainsKey(new MongoId(id));

    private static ResolvedVariant Resolve(VariantConfig v, string itemId) => new()
    {
        Id = v.Id,
        VariantId = v.Id,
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
        TobaccoTexture = string.IsNullOrEmpty(v.Look?.TobaccoTexture) ? null : v.Look.TobaccoTexture,
        CigaretteGloss = v.Look?.CigaretteGloss ?? false,
        Cigar = string.IsNullOrEmpty(v.Look?.Cigar) ? null : v.Look.Cigar.ToLowerInvariant(),
        CigarLeafTexture = string.IsNullOrEmpty(v.Look?.CigarLeafTexture) ? null : v.Look.CigarLeafTexture,
        CigarTrimTexture = string.IsNullOrEmpty(v.Look?.CigarTrimTexture) ? null : v.Look.CigarTrimTexture,
        CigarTrimNormal = string.IsNullOrEmpty(v.Look?.CigarTrimNormal) ? null : v.Look.CigarTrimNormal,
        CigarBoxTexture = string.IsNullOrEmpty(v.Look?.CigarBoxTexture) ? null : v.Look.CigarBoxTexture,
        CigarBoxNormal = string.IsNullOrEmpty(v.Look?.CigarBoxNormal) ? null : v.Look.CigarBoxNormal,
        BackgroundColor = Variants.IsHexColor(v.Item?.BackgroundColor) ? v.Item!.BackgroundColor : null,
        DurationScale = v.Gameplay?.DurationScale,
        RequireLighter = v.Gameplay?.RequireLighter,
        EnergyDrainPercent = SmokeEffects.EnergyDrain(v.Gameplay?.Effects)?.Value,
        EnergyDrainDelay = SmokeEffects.EnergyDrain(v.Gameplay?.Effects)?.Delay,
        EnergyDrainDuration = SmokeEffects.EnergyDrain(v.Gameplay?.Effects)?.Duration,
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

    /// <summary>The Scav junkbox takes barter items by category; a pack made food (PackItem) fell out of it. Every pack goes back in by its
    /// own id, so the box still refuses other food.</summary>
    private const string ScavJunkbox = "5b7c710788a4506dec015957";

    private void AllowInJunkbox(List<VariantConfig> used)
    {
        if (!templates.Items.TryGetValue(new MongoId(ScavJunkbox), out var box))
        {
            logger.Warning("[Smoker] Scav junkbox not found: cigarettes can't be put in it.");
            return;
        }

        var filter = box.Properties?.Grids?.FirstOrDefault()?.Properties?.Filters?.FirstOrDefault();
        if (filter?.Filter == null)
        {
            logger.Warning("[Smoker] The Scav junkbox has no item filter to add to: cigarettes can't be put in it.");
            return;
        }

        foreach (var v in used)
        {
            filter.Filter.Add(new MongoId(v.ItemId));
        }
    }

    private bool Clone(VariantConfig v)
    {
        var baseId = new MongoId(v.CloneFrom!);
        var handbook = templates.Handbook.Items.FirstOrDefault(h => h.Id == baseId);
        var flea = v.Item?.FleaPrice ?? v.Trade?.FleaPrice ?? (templates.Prices.TryGetValue(baseId, out var p) ? p : 0);
        return Create(v, v.ItemId, "smoker_" + v.Id, handbook?.ParentId, v.Item?.HandbookPrice ?? v.Trade?.HandbookPrice ?? handbook?.Price, flea,
            v.Name!, v.ShortName, v.Description);
    }

    private bool Create(VariantConfig v, string itemId, string internalName, MongoId? handbookParent, double? handbookPrice, double flea,
        string name, string? shortName, string? description)
    {
        var result = customItems.CreateItemFromClone(new NewItemFromCloneDetails
        {
            ItemTplToClone = new MongoId(v.CloneFrom!),
            ParentId = new MongoId(PackItem.FoodParent),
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
                            logger.Debug($"[Smoker] Variant '{v.Id}': {itemId} can spawn in {count} container type(s) on {name}.");      // (every raid: detail only)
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
                            var source = template?.Items?.FirstOrDefault(i => i.Template == baseId && string.IsNullOrEmpty(i.ParentId));
                            if (template?.Items == null || source == null)
                            {
                                continue;       // (most of a map's spots: nothing copied for them)
                            }

                            var items = template.Items.ToList();
                            if (items.Any(i => i.Template == newId) || spawnpoint.ItemDistribution == null)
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
        var slots = settings.Slots is { Count: > 0 } s ? s : ["Pockets", "Backpack", "TacticalVest"];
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

        if (added == 0)
        {
            logger.Info($"[Smoker] Variant '{v.Id}': no chosen bot type carries its base pack in the chosen slots, so no bot carries {newId}.");
        }
        else
        {
            logger.Debug($"[Smoker] Variant '{v.Id}': {newId} added to {added} bot inventory pool(s).");
        }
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

    /// <summary>A variant's stimulator buffs (SmokeEffects) as the game's own: listed in the globals under its own name, which
    /// the pack's StimulatorBuffs names. A variant without any clears the name (MakeSmokable already did).</summary>
    private void RegisterBuffs(TemplateItem item, VariantConfig v)
    {
        var buffs = SmokeEffects.Buffs(v.Gameplay?.Effects);
        if (buffs.Count == 0)
        {
            return;
        }

        var stimulator = globals.Configuration.Health.Effects.Stimulator;
        stimulator.Buffs[SmokeEffects.BuffsName(v)] = buffs;
        item.Properties!.StimulatorBuffs = SmokeEffects.BuffsName(v);
        logger.Debug($"[Smoker] Variant '{v.Id}': {buffs.Count} effect(s) once a cigarette is lit ({string.Join(", ", buffs.Select(b => b.BuffType == "SkillRate" ? b.SkillName : b.BuffType))}).");
    }

    /// <summary>Every language's description of a pack gets the lines PackDescription adds under its own (written in English). The
    /// game's locales load lazily, so this runs as each one is first read.</summary>
    private void RegisterDescriptions(SmokerConfig config, List<VariantConfig> used)
    {
        // (a pack with nothing to add keeps its own text untouched: nothing is registered for it)
        var texts = used.Select(v => (Key: $"{v.ItemId} Description", Text: PackDescription.For(config, v)))
            .Where(t => t.Text.Length > 0).ToDictionary(t => t.Key, t => t.Text);
        if (texts.Count == 0)
        {
            return;
        }

        foreach (var language in locales.Global.Values)
        {
            language.AddTransformer(strings =>
            {
                if (strings != null)
                {
                    foreach (var (key, text) in texts)
                    {
                        strings[key] = PackDescription.Under(strings.TryGetValue(key, out var own) ? own : null, text) ?? "";
                    }
                }

                return strings;
            });
        }
    }

}
