using Gitunia.Core.Config.Models;

namespace Gitunia.Tui.Views.Theme;

/// <summary>The contrast ratios one <see cref="ContrastLevel"/> asks of the scheme built from the terminal.</summary>
/// <param name="Text">Text and palette colours on the page and its quiet tints.</param>
/// <param name="AccentOnSelection">Accent colours on the selection bar; 0 where the selected row raises its own.</param>
/// <param name="SelectedRow">Text on a selected row, raised there only; 0 to leave it.</param>
/// <param name="Muted">Secondary text.</param>
/// <param name="Subtle">Whitespace marks.</param>
/// <param name="Divider">Lines between panes.</param>
/// <param name="Mark">Whitespace marks in a Visual range.</param>
/// <param name="Headroom">What black or white text must keep on a tint, so that <paramref name="Text"/> is reachable.</param>
public sealed record ContrastTargets(
    double Text,
    double AccentOnSelection,
    double SelectedRow,
    double Muted,
    double Subtle,
    double Divider,
    double Mark,
    double Headroom)
{
    // Below this a colour is practically invisible. The terminal level moves only those.
    private static readonly ContrastTargets AsTerminal = new(2.0, 0, 2.0, 2.0, 1.5, 1.5, 1.5, 5.5);

    // Accents on the focused selection bar get 3.5 (#934): a bar that visible cannot also give them 4.5.
    private static readonly ContrastTargets AsReadable = new(4.5, 3.5, 0, 4.5, 2.2, 3.0, 3.0, 5.5);

    private static readonly ContrastTargets AsHigh = new(7.0, 4.5, 0, 5.5, 3.0, 4.5, 3.0, 8.0);

    /// <summary>The ratios of a level.</summary>
    /// <param name="level">The level.</param>
    public static ContrastTargets For(ContrastLevel level) => level switch
    {
        ContrastLevel.Readable => AsReadable,
        ContrastLevel.High => AsHigh,
        _ => AsTerminal,
    };
}
