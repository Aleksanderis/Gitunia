using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Overlays;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Overlays;

/// <summary>
/// Lays out a confirm dialog: the title, what will happen, what cannot be undone (in the warning colour, left out when there is nothing to warn about) and the two answers, each
/// on a row of its own so a click can answer it. Centred on the screen; there is no dialog (null) when it does not fit, and then
/// the action must not start, because an answer nobody can read is no confirmation.
/// </summary>
public static class ConfirmFrameBuilder
{
    private const string NoLabel = "Cancel (Esc does the same)";

    /// <summary>The dialog for a screen, or null when it does not fit.</summary>
    public static OverlayFrame? Build(
        ConfirmPrompt prompt,
        int screenWidth,
        int screenHeight,
        GraphGlyphSet glyphs,
        ChipKeys? keys = null)
    {
        if (!ConfirmLayout.Fits(prompt, screenWidth, screenHeight))
        {
            return null;
        }

        var width = ConfirmLayout.WidthFor(prompt, screenWidth);
        var textWidth = ConfirmLayout.TextWidth(width);
        var lines = new List<StyledLine> { OverlayBox.Title(prompt.Title, width, glyphs) };
        foreach (var paragraph in prompt.Lines)
        {
            lines.AddRange(Wrapped(paragraph, textWidth, width, glyphs, SegmentRole.Plain));
        }

        lines.Add(OverlayBox.Text(string.Empty, width, glyphs));
        if (prompt.HasConsequence)
        {
            lines.AddRange(Wrapped(prompt.Consequence, textWidth, width, glyphs, SegmentRole.Error));
            lines.Add(OverlayBox.Text(string.Empty, width, glyphs));
        }

        lines.Add(ActionRow.Answer(Key(ActionIds.ConfirmYes, keys), prompt.YesLabel, width, glyphs));
        lines.Add(ActionRow.Answer(Key(ActionIds.ConfirmNo, keys), NoLabel, width, glyphs));
        lines.Add(OverlayBox.Bottom(width, glyphs));
        var top = Math.Max(0, (screenHeight - lines.Count) / 2);

        return new OverlayFrame((screenWidth - width) / 2, top, lines) { ListsKeys = true };
    }

    /// <summary>
    /// Which answer the row <paramref name="frameLine"/> of a frame of <paramref name="frameHeight"/> rows holds,
    /// null for any other row.
    /// </summary>
    public static ConfirmAnswer? AnswerAt(int frameLine, int frameHeight)
    {
        var yesLine = frameHeight - 1 - ConfirmLayout.AnswerRows;
        if (frameLine == yesLine)
        {
            return ConfirmAnswer.Yes;
        }

        return frameLine == yesLine + 1 ? ConfirmAnswer.No : null;
    }

    private static IEnumerable<StyledLine> Wrapped(
        string text,
        int textWidth,
        int width,
        GraphGlyphSet glyphs,
        SegmentRole role) =>
        HelpFrameBuilder.WrapText(text, textWidth).Select(line => OverlayBox.Text(line, width, glyphs, role));

    private static string Key(ActionId action, ChipKeys? keys) =>
        ActionRow.KeysOf(action, KeyBindingTable.GlobalView, KeyMode.Confirm, keys);
}
