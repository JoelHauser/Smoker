namespace Smoker.Server;

/// <summary>What a pack's description adds under the item's own text. Pure (no server state). The item's own effect rows already
/// show what one cigarette does (client PackEffects), so only what they can't show is added: a lighter being needed and a slower
/// energy drain. Nothing at all for most packs: the description is then exactly the author's (or the game's) text.</summary>
public static class PackDescription
{
    /// <summary>The added text under the item's own text (a blank line between), alone if it has none, or the item's own text
    /// untouched when nothing is added.</summary>
    public static string? Under(string? flavour, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return flavour;
        }

        return string.IsNullOrWhiteSpace(flavour) ? text : flavour.Trim() + "\n\n" + text;
    }

    /// <summary>The lines to add; empty when there are none.</summary>
    public static string For(SmokerConfig config, VariantConfig v)
    {
        var g = v.Gameplay ?? new VariantGameplay();
        var lines = new List<string>();
        if (g.RequireLighter ?? config.Packs.RequireLighter)
        {
            lines.Add("Needs a lighter in your gear.");
        }

        if (SmokeEffects.DescriptionLine(g.Effects) is { } drain)
        {
            lines.Add(drain);
        }

        return string.Join("\n", lines);
    }
}
