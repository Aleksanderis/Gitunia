using Gitunia.Core.Diff;
using Gitunia.Core.Text;
using Gitunia.Tui.Rendering.Diff;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Styling;
using Xunit;

namespace Gitunia.Tui.Tests.Rendering.Diff;

/// <summary>Sideways scrolling of the text of diff rows, unified and side by side (#1528).</summary>
[Trait("Os", "Independent")]
public class DiffHorizontalScrollTests
{
    private const int Digits = 3;
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyz0123456789";
    private static readonly GraphGlyphSet Glyphs = GraphGlyphSet.Unicode;

    [Fact]
    public void GivenAScrolledRow_WhenRendering_ThenTheGutterAndMarkerStayAndTheTextStartsLater()
    {
        var row = new DiffRow(DiffRowKind.Added, Alphabet, null, 12, 0);

        var plain = DiffRowRenderer.Render(row, 30, Digits, null, false, Glyphs);
        var scrolled = DiffRowRenderer.Render(row, 30, Digits, null, false, Glyphs, scroll: 8);

        Assert.StartsWith("     12 +abcdef", plain.Text, StringComparison.Ordinal);
        Assert.StartsWith("     12 +ijklmn", scrolled.Text, StringComparison.Ordinal);
        Assert.Equal(30, TextWidth.Of(scrolled.Text));
    }

    [Fact]
    public void GivenARowScrolledToItsEnd_WhenRendering_ThenTheRestOfTheLineShowsWithoutAnEllipsis()
    {
        var row = new DiffRow(DiffRowKind.Context, Alphabet, 1, 1, 0);

        var line = DiffRowRenderer.Render(row, 30, Digits, null, false, Glyphs, scroll: 20);

        Assert.EndsWith("uvwxyz0123456789", line.Text.TrimEnd(), StringComparison.Ordinal);
        Assert.DoesNotContain(Glyphs.Ellipsis, line.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenHeadersAndNotes_WhenRenderingScrolled_ThenTheyDoNotMove()
    {
        var header = new DiffRow(DiffRowKind.FileHeader, "src/a-long-path-to-a-file.txt", null, null, 0);
        var note = new DiffRow(DiffRowKind.Note, "Binary file changed", null, null, 0);

        Assert.Equal(
            DiffRowRenderer.Render(header, 40, Digits, null, false, Glyphs).Text,
            DiffRowRenderer.Render(header, 40, Digits, null, false, Glyphs, scroll: 8).Text);
        Assert.Equal(
            DiffRowRenderer.Render(note, 40, Digits, null, false, Glyphs).Text,
            DiffRowRenderer.Render(note, 40, Digits, null, false, Glyphs, scroll: 8).Text);
    }

    [Fact]
    public void GivenAWideCharacterCutByTheEdge_WhenRendering_ThenABlankColumnTakesItsPlace()
    {
        var row = new DiffRow(DiffRowKind.Added, "\u65e5\u672c\u8a9e", null, 1, 0);

        var line = DiffRowRenderer.Render(row, 30, Digits, null, false, Glyphs, scroll: 1);

        Assert.StartsWith("      1 + \u672c\u8a9e", line.Text, StringComparison.Ordinal);
        Assert.Equal(30, TextWidth.Of(line.Text));
    }

    [Fact]
    public void GivenASearchMatchBehindTheEdge_WhenRenderingScrolled_ThenTheMatchInViewStaysHighlighted()
    {
        var row = new DiffRow(DiffRowKind.Added, "needle then x then needle", null, 1, 0);

        var line = DiffRowRenderer.Render(row, 40, Digits, "needle", false, Glyphs, scroll: 12);

        var matches = line.Segments.Where(segment => segment.Role == SegmentRole.SearchMatch).ToList();
        Assert.Equal("needle", Assert.Single(matches).Text);
    }

    [Fact]
    public void GivenAPairedSplitLine_WhenRenderingScrolled_ThenBothSidesScrollAndKeepTheirNumbers()
    {
        var document = Document(
            new DiffRow(DiffRowKind.Removed, Alphabet, 4, null, 0),
            new DiffRow(DiffRowKind.Added, Alphabet.ToUpperInvariant(), null, 4, 0));
        var line = DiffSplitLayout.Build(document).Lines[0];

        var text = DiffSplitRenderer.Render(document, line, 0, 41, Digits, null, false, false, Glyphs, scroll: 8).Text;

        Assert.Equal("  4 -ijklmnopqrstuv…│  4 +IJKLMNOPQRSTUV…", text);
        Assert.Equal(41, TextWidth.Of(text));
    }

    [Fact]
    public void GivenAScrolledUnifiedRow_WhenLookingForTheTextUnderThePointer_ThenTheIndexIncludesTheScroll()
    {
        var row = new DiffRow(DiffRowKind.Context, Alphabet, 1, 1, 0);
        var document = new DiffDocument([row], [], [], [["f"]], 1);
        var prefix = DiffRowRenderer.PrefixWidth(row, Digits);
        var geometry = new DiffTextGeometry(document, null, null, 40, Digits, scroll: 8);

        var hit = geometry.PositionAt(0, prefix + 2, null);

        Assert.Equal(10, hit.Position.Column);
        Assert.Equal(new TextPosition(0, 8), geometry.StartOf(0, false));
    }

    [Fact]
    public void GivenAScrolledRow_WhenAskingWhereACharacterIsDrawn_ThenItsColumnsAreShiftedLeftAndHiddenOnesHaveNone()
    {
        var row = new DiffRow(DiffRowKind.Context, Alphabet, 1, 1, 0);
        var document = new DiffDocument([row], [], [], [["f"]], 1);
        var prefix = DiffRowRenderer.PrefixWidth(row, Digits);
        var geometry = new DiffTextGeometry(document, null, null, 40, Digits, scroll: 8);

        var shown = geometry.ColumnsOf(0, false, new ColumnSpan(10, 12));
        var hidden = geometry.ColumnsOf(0, false, new ColumnSpan(2, 4));

        Assert.Equal(new DiffTextColumns(prefix + 2, prefix + 5), shown);
        Assert.Null(hidden);
    }

    private static DiffDocument Document(params DiffRow[] rows) => new(rows, [], [], [], 20);
}
