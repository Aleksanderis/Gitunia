using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Overlays;

// Frame borders of the conflict editor.
public static partial class ConflictEditorFrameBuilder
{
    private static string Vertical(GraphGlyphSet glyphs) =>
        glyphs.For(LineDirections.Up | LineDirections.Down).ToString();

    // A rule across the frame, joined to both side borders; `closesUp` columns meet the pane dividers above it.
    private static StyledLine Rule(int width, GraphGlyphSet glyphs, List<int> closesUp)
    {
        var inner = OverlayBox.InnerWidth(width);
        var chars = new string(glyphs.Horizontal, inner).ToCharArray();
        foreach (var column in closesUp)
        {
            chars[column] = Joint(glyphs, LineDirections.Left | LineDirections.Right | LineDirections.Up);
        }

        var opening = Joint(glyphs, LineDirections.Up | LineDirections.Down | LineDirections.Right);
        var closing = Joint(glyphs, LineDirections.Up | LineDirections.Down | LineDirections.Left);

        return new StyledLine(
        [
            new StyledSegment(opening.ToString(), SegmentRole.FocusedBorder),
            new StyledSegment(new string(chars), SegmentRole.FocusedBorder),
            new StyledSegment(closing.ToString(), SegmentRole.FocusedBorder),
        ]);
    }

    // The top border with the title set into it: `╭─ Conflict: file  conflict 1 of 2 ────╮`.
    private static StyledLine TopBorder(string title, int width, GraphGlyphSet glyphs)
    {
        var inner = OverlayBox.InnerWidth(width);
        var horizontal = glyphs.Horizontal.ToString();
        var label = TextWidth.Fit($" {title} ", Math.Max(0, inner - 1), glyphs.Ellipsis);
        var fill = Math.Max(0, inner - 1 - TextWidth.Of(label));
        var opening = Joint(glyphs, LineDirections.Down | LineDirections.Right);
        var closing = Joint(glyphs, LineDirections.Down | LineDirections.Left);

        return new StyledLine(
        [
            new StyledSegment(opening.ToString(), SegmentRole.FocusedBorder),
            new StyledSegment(horizontal, SegmentRole.FocusedBorder),
            new StyledSegment(label, SegmentRole.Heading),
            new StyledSegment(string.Concat(Enumerable.Repeat(horizontal, fill)), SegmentRole.FocusedBorder),
            new StyledSegment(closing.ToString(), SegmentRole.FocusedBorder),
        ]);
    }

    // Corners and junctions are a plus sign in the ASCII set, as in the other overlays.
    private static char Joint(GraphGlyphSet glyphs, LineDirections directions) =>
        glyphs.IsAscii ? '+' : glyphs.For(directions);
}
