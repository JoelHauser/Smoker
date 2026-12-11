using System.Globalization;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Models.Spt.Tables.Globals;

namespace Smoker.Server;

/// <summary>One extra effect of a cigarette (gameplay.effects). Every one starts once the cigarette is lit (since 2026-12-08, weapon up
/// or down: the client gives a cigarette's effects at the light-up, so one put out early keeps them), and lasts as set.</summary>
public sealed class VariantEffect
{
    /// <summary>A key of <see cref="SmokeEffects.Kinds"/>: healthRate, skill, energyDrain...</summary>
    public string Type { get; set; } = "";

    /// <summary>The amount in the kind's unit (HP per second, skill levels, percent...); unused by the kinds with none.</summary>
    public double Value { get; set; }

    /// <summary>Seconds after the cigarette is lit before it starts.</summary>
    public double Delay { get; set; }

    /// <summary>Seconds it lasts once started; unused by the instant kinds.</summary>
    public double Duration { get; set; }

    /// <summary>The skill, for type "skill": one of <see cref="SmokeEffects.Skills"/>.</summary>
    public string? Skill { get; set; }
}

/// <summary>The effects a cigarette can have on top of energy, hydration and pain relief, and how each reaches the game.
/// Most are the game's own stimulator buffs (the system energy drinks, Superwater and stims use), registered in the globals under
/// <see cref="BuffsName"/> and named in the pack's StimulatorBuffs; the game applies them once per cigarette (at its light-up), a second
/// cigarette of the same pack refreshing them (the client keeps it at one cigarette's worth: StimStrength). The cures are the
/// game's damage-effect removals (effects_damage), also at the end. energyDrain has no game equivalent: the client scales the
/// game's passive energy drain while it lasts (EnergyDrain).</summary>
public static class SmokeEffects
{
    public enum Timing { Timed, Instant }

    /// <param name="GameBuff">The game's buff type (globals Stimulator.Buffs BuffType), or null when not a buff.</param>
    /// <param name="Cure">The game's damage effect removed at the end (effects_damage), or null.</param>
    public sealed record Kind(string Key, string? GameBuff, DamageEffectType? Cure, Timing When, double Min, double Max,
        double MaxDuration, bool Integer, bool AbsoluteValue)
    {
        public bool HasValue => Max > Min;
        public bool HasDuration => When == Timing.Timed;
        public bool HasDelay => Cure == null;
    }

    /// <summary>The ranges are what the game's own items stay within (globals, 0.16.9), a little wider; enough to never break a
    /// raid by accident. Values outside them stop the variant loading with a message.</summary>
    public static readonly IReadOnlyDictionary<string, Kind> Kinds = new Dictionary<string, Kind>(StringComparer.Ordinal)
    {
        // regeneration over time, per second
        ["healthRate"] = new("healthRate", "HealthRate", null, Timing.Timed, -2, 5, 1800, false, true),
        ["energyRate"] = new("energyRate", "EnergyRate", null, Timing.Timed, -1, 1, 1800, false, true),
        ["hydrationRate"] = new("hydrationRate", "HydrationRate", null, Timing.Timed, -1, 1, 1800, false, true),
        // temporary stat changes
        ["skill"] = new("skill", "SkillRate", null, Timing.Timed, -10, 10, 3600, true, true),
        ["maxStamina"] = new("maxStamina", "MaxStamina", null, Timing.Timed, -50, 50, 1800, false, true),
        ["staminaRate"] = new("staminaRate", "StaminaRate", null, Timing.Timed, -3, 3, 1800, false, true),
        ["weightLimit"] = new("weightLimit", "WeightLimit", null, Timing.Timed, -0.5, 0.5, 1800, false, false),
        ["energyDrain"] = new("energyDrain", null, null, Timing.Timed, 1, 90, 3600, false, true),
        // side effects (drawbacks)
        ["tremor"] = new("tremor", "HandsTremor", null, Timing.Timed, 0, 0, 600, false, true),
        ["tunnelVision"] = new("tunnelVision", "QuantumTunnelling", null, Timing.Timed, 0, 0, 600, false, true),
        // instant
        ["stopBleeding"] = new("stopBleeding", "RemoveAllBloodLosses", null, Timing.Instant, 0, 0, 0, false, true),
        ["cureContusion"] = new("cureContusion", null, DamageEffectType.Contusion, Timing.Instant, 0, 0, 0, false, true),
        ["cureIntoxication"] = new("cureIntoxication", null, DamageEffectType.Intoxication, Timing.Instant, 0, 0, 0, false, true),
        ["cureRadiation"] = new("cureRadiation", null, DamageEffectType.RadExposure, Timing.Instant, 0, 0, 0, false, true),
    };

    /// <summary>The skills the game's own consumables change (globals SkillRate buffs).</summary>
    public static readonly string[] Skills =
        ["Attention", "Charisma", "Endurance", "Health", "Immunity", "Intellect", "MagDrills", "Memory", "Metabolism", "Perception", "Strength", "StressResistance", "Vitality"];

    public const int MaxEffects = 16;
    public const double MaxDelay = 600;

    /// <summary>The game takes energy once a minute (globals Existence.EnergyLoopTime 60), so a slower drain shorter than that could
    /// miss every one.</summary>
    public const double MinDrainSeconds = 60;

    /// <summary>The globals key of a variant's buffs. The client knows a cigarette's buffs by this prefix.</summary>
    public const string BuffsPrefix = "Buffs_smoker_";

    public static string BuffsName(VariantConfig v) => BuffsPrefix + v.Id;

    public static void Validate(List<VariantEffect>? effects, List<string> errors)
    {
        if (effects == null)
        {
            return;
        }

        if (effects.Count > MaxEffects)
        {
            errors.Add($"gameplay.effects can hold at most {MaxEffects} effects");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < effects.Count; i++)
        {
            var e = effects[i];
            var at = $"gameplay.effects[{i}]";
            if (e == null || !Kinds.TryGetValue(e.Type ?? "", out var kind))
            {
                errors.Add($"{at}.type '{e?.Type}' is not one of: {string.Join(", ", Kinds.Keys)}");
                continue;
            }

            if (kind.Key == "skill" && !Skills.Contains(e.Skill ?? ""))
            {
                errors.Add($"{at}.skill '{e.Skill}' is not one of: {string.Join(", ", Skills)}");
            }

            var key = kind.Key == "skill" ? "skill:" + e.Skill : kind.Key;
            if (!seen.Add(key))
            {
                errors.Add($"{at}: {Label(e)} is listed twice (one of each per pack)");
            }

            if (!double.IsFinite(e.Value) || !double.IsFinite(e.Delay) || !double.IsFinite(e.Duration))
            {
                errors.Add($"{at}: value, delay and duration must be numbers");
                continue;
            }

            if (kind.HasValue)
            {
                if (e.Value < kind.Min || e.Value > kind.Max || e.Value == 0)
                {
                    errors.Add($"{at}.value must be {N(kind.Min)} to {N(kind.Max)}, not 0 ({kind.Key})");
                }
                else if (kind.Integer && Math.Abs(e.Value - Math.Round(e.Value)) > 1e-9)
                {
                    errors.Add($"{at}.value must be a whole number ({kind.Key})");
                }
            }

            if (kind.HasDelay && (e.Delay < 0 || e.Delay > MaxDelay))
            {
                errors.Add($"{at}.delay must be 0-{N(MaxDelay)} seconds");
            }

            var minDuration = kind.Key == "energyDrain" ? MinDrainSeconds : 1;
            if (kind.HasDuration && (e.Duration < minDuration || e.Duration > kind.MaxDuration))
            {
                errors.Add($"{at}.duration must be {N(minDuration)}-{N(kind.MaxDuration)} seconds ({kind.Key})");
            }
        }
    }

    /// <summary>The game buffs of these effects, one cigarette's worth each (the client applies a cigarette's buffs at full
    /// strength: StimStrength). Empty when none of them is a buff.</summary>
    public static List<StimulatorBuff> Buffs(IEnumerable<VariantEffect>? effects)
    {
        var list = new List<StimulatorBuff>();
        foreach (var e in effects ?? [])
        {
            if (!Kinds.TryGetValue(e.Type, out var kind) || kind.GameBuff == null)
            {
                continue;
            }

            list.Add(new StimulatorBuff
            {
                BuffType = kind.GameBuff,
                Chance = 1,
                // the game activates a buff with no delay at once and one with a delay on its first update past it: same thing
                Delay = Math.Max(0, e.Delay),
                Duration = kind.HasDuration ? e.Duration : 1,
                Value = kind.HasValue ? e.Value : 0,
                AbsoluteValue = kind.AbsoluteValue,
                SkillName = kind.Key == "skill" ? e.Skill ?? "" : "",
            });
        }

        return list;
    }

    /// <summary>The damage effects a cigarette removes (at its light-up).</summary>
    public static IEnumerable<DamageEffectType> Cures(IEnumerable<VariantEffect>? effects) =>
        (effects ?? []).Select(e => Kinds.TryGetValue(e.Type, out var k) ? k.Cure : null).OfType<DamageEffectType>().Distinct();

    /// <summary>The slower energy drain, if the variant has one.</summary>
    public static VariantEffect? EnergyDrain(IEnumerable<VariantEffect>? effects) =>
        (effects ?? []).FirstOrDefault(e => e.Type == "energyDrain");

    /// <summary>The description line for the effect the game can't list itself (the stimulator buffs and cures are the item's
    /// own effect rows). Null when there is none.</summary>
    public static string? DescriptionLine(IEnumerable<VariantEffect>? effects)
    {
        var drain = EnergyDrain(effects);
        if (drain == null)
        {
            return null;
        }

        var when = drain.Delay > 0 ? $"starting {Time(drain.Delay)} after" : "after";
        return $"Energy drains {N(drain.Value)}% slower for {Time(drain.Duration)} {when} lighting a cigarette.";
    }

    public static string Label(VariantEffect e) => e.Type == "skill" ? $"skill {e.Skill}" : e.Type;

    public static string Time(double seconds) =>
        seconds >= 60 && Math.Abs(seconds % 60) < 0.01 ? $"{N(seconds / 60)} min" : $"{N(seconds)} s";

    private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
}
