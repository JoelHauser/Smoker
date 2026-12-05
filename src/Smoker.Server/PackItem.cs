using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Mod;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Smoker.Server;

/// <summary>A cigarette pack as an item the game can smoke: a food item (the game has no smoking) played with the beef
/// snack's hands prefab, which the client replaces with the smoking animation. Its resource is the cigarettes in it; one
/// use takes one (the client trims the amount). Use time, energy, hydration and painkiller are a pack's worth, so one
/// cigarette's share is the per-cigarette value; they apply once, when the cigarette is finished.</summary>
public static class PackItem
{
    /// <summary>The handbook's food category: the game treats an item under it as something to eat or drink.</summary>
    public const string FoodParent = "5448e8d04bdc2ddf718b4569";

    public static void MakeSmokable(TemplateItem item, VariantConfig v, PackConfig packs)
    {
        var g = v.Gameplay ?? new VariantGameplay();
        var p = item.Properties!;
        var cigarettes = g.Cigarettes ?? packs.Cigarettes;
        var seconds = (g.SmokeSeconds ?? packs.SmokeSeconds) * (g.DurationScale ?? 1);
        var pain = g.PainReliefSeconds ?? packs.PainReliefSeconds;

        item.Parent = new MongoId(FoodParent);
        p.MaxResource = cigarettes;
        p.StackMaxSize = 1;
        p.UsePrefab = new Prefab { Path = packs.UsePrefab, Rcid = "" };
        if (!string.IsNullOrEmpty(packs.ItemSound))
        {
            p.ItemSound = packs.ItemSound;
        }

        p.FoodUseTime = seconds * cigarettes;
        p.FoodEffectType = "afterUse";
        // no stimulant: a cigarette does only what the item's own rows say
        p.StimulatorBuffs = "";
        p.EffectsHealth = new Dictionary<HealthFactor, EffectsHealthProperties>
        {
            [HealthFactor.Energy] = new() { Value = (g.EnergyPerCigarette ?? packs.EnergyPerCigarette) * cigarettes },
            [HealthFactor.Hydration] = new() { Value = (g.HydrationPerCigarette ?? packs.HydrationPerCigarette) * cigarettes },
        };
        p.EffectsDamage = pain > 0
            ? new Dictionary<DamageEffectType, EffectsDamageProperties> { [DamageEffectType.Pain] = new() { Delay = 0, Duration = pain * cigarettes } }
            : new Dictionary<DamageEffectType, EffectsDamageProperties>();
        // removed by a finished cigarette, as Superwater removes radiation (MedEffect.Residue: present is enough)
        foreach (var cure in SmokeEffects.Cures(g.Effects))
        {
            p.EffectsDamage[cure] = new() { Delay = 0, Duration = 0 };
        }
    }

    /// <summary>A variant's own item stats (item.*), over the clone's.</summary>
    public static void ApplyStats(TemplateItem item, VariantItemStats? stats)
    {
        var p = item.Properties;
        if (stats == null || p == null)
        {
            return;
        }

        if (stats.Weight is { } weight)
        {
            p.Weight = weight;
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

        // (a #RRGGBB is drawn by the client: the game reads its own colour names only)
        if (!string.IsNullOrEmpty(stats.BackgroundColor) && !Variants.IsHexColor(stats.BackgroundColor))
        {
            p.BackgroundColor = stats.BackgroundColor;
        }
    }

}
