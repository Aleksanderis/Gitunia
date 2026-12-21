using Gitunia.Core.Hints;
using Gitunia.Core.Keymap;
using Gitunia.Tui.Rendering.Graph;

namespace Gitunia.Tui.Rendering.Styling;

/// <summary>One entry of a hint row: the key text (bold) and what it does; an empty key is a plain note.</summary>
/// <param name="Keys">The key text, such as <c>Enter</c> or <c>j/k</c>; empty for a plain note.</param>
/// <param name="Label">What the key does.</param>
public readonly record struct HintItem(string Keys, string Label)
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
    /// <param name="ascii">Whether the arrow keys are spelled <c>^ v &lt; &gt;</c> (the ASCII glyph tier).</param>
    public static IEnumerable<HintItem> Items(IEnumerable<KeyHint> hints, bool ascii = false) =>
        hints.Select(hint => new HintItem(ascii ? AsciiArrows(hint.Keys) : hint.Keys, hint.Description));

    /// <summary>The key text with the arrow glyphs replaced by <c>^ v &lt; &gt;</c>, each still one column.</summary>
    /// <param name="keys">The key text of a hint.</param>
    public static string AsciiArrows(string keys) =>
        keys.Replace(GlyphLiterals.Ahead, "^")
            .Replace(GlyphLiterals.Behind, "v")
            .Replace(GlyphLiterals.KeyLeft, "<")
            .Replace(GlyphLiterals.KeyRight, ">");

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

    /// <summary>Columns <paramref name="item"/> takes as <see cref="AppendOne"/> draws it.</summary>
    /// <param name="item">The hint.</param>
    public static int Width(HintItem item) => item.Keys.Length == 0
        ? TextWidth.Of(item.Label)
        : TextWidth.Of(KeyFormatter.BreakLigatures(item.Keys)) + 1 + TextWidth.Of(item.Label);

    /// <summary>Like <see cref="Append"/>, but stops before the first hint that does not fit in the builder's remaining
    /// columns (the caller puts the rest on another row).</summary>
    /// <param name="builder">The line being built.</param>
    /// <param name="items">The hints, left to right.</param>
    /// <param name="gap">The text between two hints.</param>
    /// <param name="spans">The columns of each hint drawn.</param>
    /// <returns>How many hints were drawn.</returns>
    public static int AppendFitting(LineBuilder builder, IEnumerable<HintItem> items, string gap, List<HintSpan> spans)
    {
        var count = 0;
        foreach (var item in items)
        {
            var lead = count == 0 ? Margin : gap;
            if (TextWidth.Of(lead) + Width(item) > builder.Remaining)
            {
                break;
            }

            builder.Append(lead, SegmentRole.Status);
            var start = builder.Used;
            AppendOne(builder, item);
            spans.Add(new HintSpan(start, builder.Used - start));
            count++;
        }

        return count;
    }

    /// <summary>Appends one hint without margin or gap: its key in the key style, then its label.</summary>
    public static void AppendOne(LineBuilder builder, HintItem item)
    {
        if (item.Keys.Length == 0)
        {
            builder.Append(item.Label, SegmentRole.Status);
            return;
        }

        builder.Append(KeyFormatter.BreakLigatures(item.Keys), SegmentRole.BarKeyLabel);
        builder.Append($" {item.Label}", SegmentRole.Status);
    }
}
