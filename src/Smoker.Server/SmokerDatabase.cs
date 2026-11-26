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
        foreach (var v in WithLegacyIds(config))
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
                logger.Warning($"[Smoker] Variant '{v.Id}' skipped: {string.Join("; ", errors)}.");
                continue;
            }

            try
            {
                if (!string.IsNullOrEmpty(v.CloneFrom) && !Clone(v))
                {
                    continue;
                }

                if (!ConvertPack(v, config.Packs))
                {
                    continue;
                }

                used.Add(v);
                Resolved.Add(new ResolvedVariant
                {
                    Id = v.Id,
                    ItemId = v.ItemId,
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
                    BuffSet = config.EffectProfiles[v.Gameplay?.EffectProfile ?? "standard"].BuffSet,
                });
            }
            catch (Exception ex)
            {
                logger.Warning($"[Smoker] Variant '{v.Id}' skipped: {ex.Message}");
            }
        }

        if (config.Packs.Describe)
        {
            RegisterDescriptions(config, used);
        }

        foreach (var v in used.Where(v => !string.IsNullOrEmpty(v.CloneFrom)))
        {
            AddLoot(v);
            AddTrade(v);
        }

        var news = used.Count(v => !string.IsNullOrEmpty(v.CloneFrom));
        logger.Success($"[Smoker] {used.Count} cigarette pack type(s) are now smokable ({news} new brand(s)).");
        return Task.CompletedTask;
    }

    private bool Exists(string id) => templates.Items.ContainsKey(new MongoId(id));

    /// <summary>The configured variants plus a plain variant for every legacy packs.ids entry no variant covers.</summary>
    private static List<VariantConfig> WithLegacyIds(SmokerConfig config)
    {
        var list = (config.Variants ?? []).ToList();
        foreach (var id in config.Packs.Ids ?? [])
        {
            if (!list.Any(v => v != null && string.Equals(v.ItemId, id, StringComparison.OrdinalIgnoreCase)))
            {
                list.Add(new VariantConfig { Id = "pack-" + id, ItemId = id });
            }
        }

        return list;
    }

    private bool Clone(VariantConfig v)
    {
        var baseId = new MongoId(v.CloneFrom!);
        var handbook = templates.Handbook.Items.FirstOrDefault(h => h.Id == baseId);
        var trade = v.Trade;
        var flea = trade?.FleaPrice ?? (templates.Prices.TryGetValue(baseId, out var p) ? p : 0);
        var result = customItems.CreateItemFromClone(new NewItemFromCloneDetails
        {
            ItemTplToClone = baseId,
            ParentId = new MongoId(FoodParent),
            NewId = new MongoId(v.ItemId),
            NewItemName = "smoker_" + v.Id,
            HandbookParentId = handbook?.ParentId,
            HandbookPriceRoubles = trade?.HandbookPrice ?? handbook?.Price,
            AddToHandbook = handbook?.ParentId != null,
            FleaPriceRoubles = flea,
            AddToFleaPriceDb = flea > 0,
            AddToWeaponShelf = false,
            Locales = new Dictionary<string, LocaleDetails>
            {
                ["en"] = new() { Name = v.Name, ShortName = string.IsNullOrEmpty(v.ShortName) ? v.Name : v.ShortName, Description = v.Description ?? "" },
            },
        });

        if (result.Success != true)
        {
            logger.Warning($"[Smoker] Variant '{v.Id}' skipped: could not create item {v.ItemId} ({string.Join("; ", result.Errors ?? [])}).");
            return false;
        }

        return true;
    }

    private bool ConvertPack(VariantConfig v, PackConfig packs)
    {
        if (!templates.Items.TryGetValue(new MongoId(v.ItemId), out var item) || item.Properties == null)
        {
            logger.Warning($"[Smoker] Variant '{v.Id}' skipped: item {v.ItemId} not found.");
            return false;
        }

        var p = item.Properties;
        var n = v.Gameplay?.Cigarettes ?? packs.Cigarettes;
        var seconds = v.Gameplay?.SmokeSeconds ?? packs.SmokeSeconds;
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
            [HealthFactor.Energy] = new() { Value = packs.EnergyPerCigarette * n },
            [HealthFactor.Hydration] = new() { Value = packs.HydrationPerCigarette * n },
        };
        p.EffectsDamage = packs.PainReliefSeconds > 0
            ? new Dictionary<DamageEffectType, EffectsDamageProperties> { [DamageEffectType.Pain] = new() { Delay = 0, Duration = packs.PainReliefSeconds * n } }
            : new Dictionary<DamageEffectType, EffectsDamageProperties>();

        return true;
    }

    /// <summary>The new variant spawns wherever its base pack can, at loot.rarity x the base pack's chance. The base pack's
    /// own entries are not changed.</summary>
    private void AddLoot(VariantConfig v)
    {
        var loot = v.Loot ?? new VariantLoot();
        if (loot.Rarity <= 0)
        {
            return;
        }

        var baseId = new MongoId(v.CloneFrom!);
        var newId = new MongoId(v.ItemId);
        var rarity = loot.Rarity;
        foreach (var (name, location) in locations.GetDictionary())
        {
            if (loot.Containers && location.StaticLoot != null)
            {
                location.StaticLoot.AddTransformer(data =>
                {
                    if (data == null)
                    {
                        return data;
                    }

                    foreach (var details in data.Values)
                    {
                        var list = details.ItemDistribution?.ToList();
                        var found = list?.FirstOrDefault(d => d.Tpl == baseId && d.RelativeProbability > 0);
                        if (list == null || found == null || list.Any(d => d.Tpl == newId))
                        {
                            continue;
                        }

                        list.Add(new ItemDistribution { Tpl = newId, RelativeProbability = (float)Math.Max(1, Math.Round(found.RelativeProbability!.Value * rarity)) });
                        details.ItemDistribution = list;
                    }

                    return data;
                });
            }

            if (loot.LooseLoot && location.LooseLoot != null)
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

                        var key = Variants.StableId($"{name}|{template.Id}|{v.ItemId}");
                        items.Add(source with { Id = new MongoId(Variants.StableId("item|" + key)), Template = newId, ComposedKey = key });
                        distribution.Add(new LooseLootItemDistribution
                        {
                            ComposedKey = new ComposedKey { Key = key },
                            RelativeProbability = Math.Max(1, Math.Round(weight.Value * rarity)),
                        });
                        template.Items = items;
                        spawnpoint.ItemDistribution = distribution;
                    }

                    return data;
                });
            }
        }
    }

    private void AddTrade(VariantConfig v)
    {
        var t = v.Trade;
        if (t == null || string.IsNullOrEmpty(t.Trader))
        {
            return;
        }

        var traderId = Variants.TraderId(t.Trader)!;
        var trader = traders.GetTrader(new MongoId(traderId));
        if (trader?.Assort == null)
        {
            logger.Warning($"[Smoker] Variant '{v.Id}': trader {t.Trader} not found, not sold.");
            return;
        }

        var offerId = new MongoId(Variants.StableId($"offer|{traderId}|{v.ItemId}"));
        var assort = trader.Assort;
        assort.Items ??= [];
        if (assort.Items.Any(i => i.Id == offerId))
        {
            return;
        }

        assort.Items.Add(new Item
        {
            Id = offerId,
            Template = new MongoId(v.ItemId),
            ParentId = "hideout",
            SlotId = "hideout",
            Upd = new Upd { UnlimitedCount = t.Stock == 0, StackObjectsCount = t.Stock == 0 ? 999999 : t.Stock },
        });
        assort.BarterScheme ??= new Dictionary<MongoId, List<List<BarterScheme>>>();
        assort.BarterScheme[offerId] = [[new BarterScheme { Count = t.Price, Template = new MongoId(Variants.CurrencyIds[t.Currency]) }]];
        assort.LoyalLevelItems ??= new Dictionary<MongoId, int>();
        assort.LoyalLevelItems[offerId] = t.LoyaltyLevel;
    }

    private void RegisterDescriptions(SmokerConfig config, List<VariantConfig> used)
    {
        var details = used.ToDictionary(v => v.ItemId, v => Details(config, v));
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

    private static string Details(SmokerConfig config, VariantConfig v)
    {
        var packs = config.Packs;
        var n = v.Gameplay?.Cigarettes ?? packs.Cigarettes;
        var seconds = v.Gameplay?.SmokeSeconds ?? packs.SmokeSeconds;
        var nicotine = v.Gameplay?.Nicotine ?? 1;
        var lines = new List<string>
        {
            $"Smokable: {n} cigarettes per pack, one per use ({Number(seconds)} s). The stats listed are for one cigarette.",
            $"Per cigarette: {Signed(packs.EnergyPerCigarette)} energy, {Signed(packs.HydrationPerCigarette)} hydration" +
            (packs.PainReliefSeconds > 0 ? $", {Number(packs.PainReliefSeconds)} s of pain relief." : "."),
        };

        if (Math.Abs(nicotine - 1) > 0.01)
        {
            lines.Add(nicotine < 1 ? $"Lighter: {Number(nicotine * 100)}% of the nicotine of a standard cigarette." :
                $"Stronger: {Number(nicotine * 100)}% of the nicotine of a standard cigarette (the habit builds faster).");
        }

        lines.Add("Takes the edge off: ends hand tremor and tunnel vision, and shortens concussion, stuns and the side effects of " +
                  "stimulants and alcohol. Positive effects you already have last longer. Chain smoking works less.");

        if (packs.RequireLighter)
        {
            lines.Insert(1, "Needs a lighter or matches in your gear.");
        }

        var set = config.EffectProfiles.TryGetValue(v.Gameplay?.EffectProfile ?? "standard", out var profile) ? profile.BuffSet : config.Relief.CalmBuffSet;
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
        var buffs = globals.Configuration.Health.Effects.Stimulator.Buffs;
        foreach (var (name, entries) in config.BuffSets)
        {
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
}
