using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Screen;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Views.Lines;

/// <summary>One row of the status bar: with two rows the upper one is the hint row and the bottom one holds
/// mode, message and notice plus its share of the hints.</summary>
/// <param name="content">The screen model.</param>
/// <param name="geometry">Where the panes are.</param>
/// <param name="glyphs">The characters the bar draws with.</param>
/// <param name="row">0 for the upper row, 1 for the bottom one.</param>
public sealed class StatusBarLine(IScreenContent content, PaneGeometry geometry, GraphGlyphSet glyphs, int row = 0) : ILineSource
{
    /// <inheritdoc />
    // Each of the two rows lays out both (a few string appends per redraw), so the rows never disagree about the split.
    public StyledLine Line(int width)
    {
        var lines = ChromeBuilder.StatusLines(
            BannerRenderer.ForStatusBar(content.Model(), geometry.ScreenHeight),
            width,
            geometry.ScreenHeight,
            glyphs);

        return row < lines.Count ? lines[row] : new LineBuilder(width, glyphs.Ellipsis).Build(SegmentRole.Status);
    }
}
