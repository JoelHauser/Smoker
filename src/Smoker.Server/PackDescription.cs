using System.Globalization;

namespace Smoker.Server;

/// <summary>What a pack's description says about smoking it, under the item's own flavour text. Pure (no server state).</summary>
public static class PackDescription
{
    /// <summary>The smoking text under the item's own flavour text (a blank line between), or alone if it has none.</summary>
    public static string Under(string? flavour, string text) =>
        string.IsNullOrWhiteSpace(flavour) ? text : flavour.Trim() + "\n\n" + text;

    /// <summary>Only what the item's attribute rows can't show: the stats (energy, hydration, pain relief) are
    /// the game's own rows, per cigarette (client PackEffects).</summary>
    public static string For(SmokerConfig config, VariantConfig v)
    {
        var packs = config.Packs;
        var g = v.Gameplay ?? new VariantGameplay();
        var lines = new List<string> { Smokable(g.Cigarettes ?? packs.Cigarettes, g.DurationScale ?? 1) };
        if (g.RequireLighter ?? packs.RequireLighter)
        {
            lines.Add("Needs a lighter in your gear.");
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

    public static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
