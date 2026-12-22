using Gitunia.Core.Hints;
using Gitunia.Core.Keymap;

namespace Gitunia.Tui.Rendering.Styling;

/// <summary>One entry of a hint row: the key text (bold) and what it does; an empty key is a plain note.</summary>
/// <param name="Keys">The key text, such as <c>Enter</c> or <c>j/k</c>; empty for a plain note.</param>
/// <param name="Label">What the key does.</param>
/// <param name="IsChip">Drawn as a filled chip (the mode chip's look) instead of key and label: the help hint of the
/// status bar, the most prominent one (#1588).</param>
public readonly record struct HintItem(string Keys, string Label, bool IsChip = false)
{
    /// <summary>The text as drawn: the key, a space, the label.</summary>
    public string Text => Keys.Length == 0 ? Label : $"{Keys} {Label}";
}

/// <summary>
/// The one builder of key-plus-label rows (<c>Enter choose   Esc cancel</c>): the status bar, the palette and popup
/// footers, the operation banner and the editors' key lines all draw their hints through it, so a key always looks
/// the same: bold accent key, plain description, in the status bar's colours. Clickable chips are drawn by
/// <see cref="KeyedChip"/>, which gives a button the same look.
/// </summary>
public static class HintBar
{
    private const string Margin = " ";

    /// <summary>The items of <paramref name="hints"/>, in order.</summary>
    /// <param name="hints">The declared hints.</param>
    public static IEnumerable<HintItem> Items(IEnumerable<KeyHint> hints) =>
        hints.Select(hint => new HintItem(hint.Keys, hint.Description));

    /// <summary>The items of the status bar: like <see cref="Items"/>, with the help hint as a chip.</summary>
    /// <param name="hints">The declared hints.</param>
    public static IEnumerable<HintItem> StatusItems(IEnumerable<KeyHint> hints) =>
        hints.Select(hint => new HintItem(hint.Keys, hint.Description, hint.Actions.Contains(ActionIds.HelpShow)));

    /// <summary>Appends <paramref name="items"/> separated by <paramref name="gap"/>, starting with a one-column
    /// margin.</summary>
    /// <param name="builder">The line being built.</param>
    /// <param name="items">The hints, left to right.</param>
    /// <param name="gap">The text between two hints.</param>
    /// <returns>The columns each hint took, one entry per item, in the builder's own columns.</returns>
    public static IReadOnlyList<HintSpan> Append(LineBuilder builder, IEnumerable<HintItem> items, string gap)
    {
        var spans = new List<HintSpan>();
        var first = true;
        foreach (var item in items)
        {
            builder.Append(first ? Margin : gap, SegmentRole.Status);
            var start = builder.Used;
            AppendOne(builder, item);
            spans.Add(new HintSpan(start, builder.Used - start));
            first = false;
        }

        return spans;
    }

    /// <summary>Appends one hint without margin or gap: its key in the key style, then its label.</summary>
    public static void AppendOne(LineBuilder builder, HintItem item)
    {
        if (item.Keys.Length == 0)
        {
            builder.Append(item.Label, SegmentRole.Status);
            return;
        }

        if (item.IsChip)
        {
            builder.Append($" {item.Keys} {item.Label} ", SegmentRole.StatusMode);

            return;
        }

        builder.Append(KeyFormatter.BreakLigatures(item.Keys), SegmentRole.BarKeyLabel);
        builder.Append($" {item.Label}", SegmentRole.Status);
    }
}
