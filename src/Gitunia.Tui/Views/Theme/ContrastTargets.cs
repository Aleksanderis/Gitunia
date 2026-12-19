using Gitunia.Core.Config.Models;

namespace Gitunia.Tui.Views.Theme;

/// <summary>The contrast ratios one <see cref="ContrastLevel"/> asks of the scheme built from the terminal.</summary>
/// <param name="Text">Text and palette colours on the page and its quiet tints.</param>
/// <param name="AccentOnSelection">Accent colours on the selection bar; 0 where they are raised as drawn.</param>
/// <param name="OnTint">Text raised where it is drawn on a tint or fill; 0 where the table's colours already read.</param>
/// <param name="Muted">Secondary text.</param>
/// <param name="Subtle">Whitespace marks.</param>
/// <param name="Divider">Lines between panes.</param>
/// <param name="Mark">Whitespace marks in a Visual range.</param>
public sealed record ContrastTargets(
    double Text,
    double AccentOnSelection,
    double OnTint,
    double Muted,
    double Subtle,
    double Divider,
    double Mark)
{
    // Below this a colour is practically invisible. The terminal level moves only those, and judges them on the page.
    private static readonly ContrastTargets AsTerminal = new(2.0, 0, 2.0, 2.0, 1.5, 1.5, 1.5);

    // Accents on the focused selection bar get 3.5 (#934): a bar that visible cannot also give them 4.5.
    private static readonly ContrastTargets AsReadable = new(4.5, 3.5, 0, 4.5, 2.2, 3.0, 3.0);

    private static readonly ContrastTargets AsHigh = new(7.0, 4.5, 0, 5.5, 3.0, 4.5, 3.0);

    /// <summary>The colours are judged on the page alone, and raised where a tint would hide them.</summary>
    public bool JudgesThePageOnly => OnTint > 0;

    /// <summary>The ratios of a level.</summary>
    /// <param name="level">The level.</param>
    public static ContrastTargets For(ContrastLevel level) => level switch
    {
        ContrastLevel.Readable => AsReadable,
        ContrastLevel.High => AsHigh,
        _ => AsTerminal,
    };
}
