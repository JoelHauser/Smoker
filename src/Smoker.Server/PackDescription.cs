using System.Globalization;
using System.Text.RegularExpressions;

namespace Smoker.Server;

/// <summary>What a pack's description says about smoking it, under the item's own flavour text: per cigarette, from the
/// same numbers the item and the buzz are built from, so the text can't drift from the effects. Pure (no server state).</summary>
public static class PackDescription
{
    public const string StandardBuzz = "Buffs_Smoker_Calm";

    /// <summary>The buff set a variant's cigarettes give: its own (gameplay.buffs), else its effect profile's.</summary>
    public static string BuzzOf(SmokerConfig config, VariantConfig v)
    {
        var g = v.Gameplay ?? new VariantGameplay();
        if (g.Buffs is { Count: > 0 })
        {
            return "Buffs_Smoker_V_" + v.Id;
        }

        return config.EffectProfiles.TryGetValue(g.EffectProfile ?? "standard", out var profile) ? profile.BuffSet : StandardBuzz;
    }

    /// <summary>The smoking text under the item's own flavour text (a blank line between), or alone if it has none.</summary>
    public static string Under(string? flavour, string text) =>
        string.IsNullOrWhiteSpace(flavour) ? text : flavour.Trim() + "\n\n" + text;

    public static string For(SmokerConfig config, VariantConfig v)
    {
        var packs = config.Packs;
        var g = v.Gameplay ?? new VariantGameplay();
        var lines = new List<string> { Smokable(g.Cigarettes ?? packs.Cigarettes, g.DurationScale ?? 1) };
        if (g.RequireLighter ?? packs.RequireLighter)
        {
            lines.Add("Needs a lighter in your gear.");
        }

        var pain = g.PainReliefSeconds ?? packs.PainReliefSeconds;
        lines.Add($"Per cigarette: {Signed(g.EnergyPerCigarette ?? packs.EnergyPerCigarette)} energy, " +
                  $"{Signed(g.HydrationPerCigarette ?? packs.HydrationPerCigarette)} hydration" +
                  (pain > 0 ? $", {Number(pain)} s of pain relief." : "."));

        var buzz = config.BuffSets.TryGetValue(BuzzOf(config, v), out var set) ? set : g.Buffs;
        if (buzz is { Count: > 0 })
        {
            lines.AddRange(Buzz(buzz));
        }

        return string.Join("\n", lines);
    }

    private static string Smokable(int cigarettes, double durationScale)
    {
        var text = $"Smokable: {cigarettes} cigarettes per pack, one per use. The stats listed are for one cigarette.";
        if (Math.Abs(durationScale - 1) < 0.01)
        {
            return text;
        }

        return text + (durationScale < 1
            ? $" It burns {Number((1 - durationScale) * 100)}% faster than most."
            : $" It burns {Number((durationScale - 1) * 100)}% slower than most.");
    }

    /// <summary>The buzz in two parts: what starts with the smoke, then what comes after it (the comedown: anything
    /// delayed past the first second).</summary>
    public static IEnumerable<string> Buzz(IReadOnlyCollection<BuffConfig> buffs)
    {
        var first = buffs.Where(b => b.Delay <= 1).ToList();
        var after = buffs.Where(b => b.Delay > 1).ToList();
        if (first.Count > 0)
        {
            yield return $"Buzzed for {Time(first.Max(b => b.Duration))}: {List(first)}.";
        }

        if (after.Count > 0)
        {
            yield return $"Then a {Time(after.Max(b => b.Duration))} comedown: {List(after)}.";
        }

        yield return $"The buzz doesn't stack: another cigarette within {Time(buffs.Max(b => b.Delay + b.Duration) - 1)} adds nothing to it.";
    }

    private static string List(IEnumerable<BuffConfig> buffs) => string.Join(", ", buffs.Select(Describe).Where(p => p != null));

    /// <summary>One buff in words, or null for a kind the text doesn't cover.</summary>
    public static string? Describe(BuffConfig buff) => buff.BuffType switch
    {
        "HealthRate" when buff.Value > 0 => $"heals {Number(buff.Value * buff.Duration)} HP over {Time(buff.Duration)}",
        "HealthRate" => $"{Signed(buff.Value * buff.Duration)} HP over {Time(buff.Duration)}",
        "EnergyRate" => $"{Signed(buff.Value * buff.Duration)} energy",
        "HydrationRate" => $"{Signed(buff.Value * buff.Duration)} hydration",
        "SkillRate" => $"{Signed(buff.Value)} {Words(buff.SkillName)}",
        "MaxStamina" => $"{Signed(buff.Value)} max stamina",
        "StaminaRate" => $"{Signed(buff.Value)} stamina recovery",
        _ => null,
    };

    /// <summary>Whole minutes as minutes, anything else in seconds.</summary>
    public static string Time(double seconds) => seconds >= 60 && seconds % 60 == 0 ? $"{Number(seconds / 60)} min" : $"{Number(seconds)} s";

    public static string Signed(double value) => (value > 0 ? "+" : "") + Number(value);

    public static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>"StressResistance" as "Stress Resistance".</summary>
    private static string Words(string name) => Regex.Replace(name ?? "", "(?<=[a-z])(?=[A-Z])", " ");
}
