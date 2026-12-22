using Gitunia.Core.Diff;
using Gitunia.Platform;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Panes;
using Gitunia.Tui.Views;
using Gitunia.Tui.Views.Lists;
using Gitunia.Tui.Views.Theme;
using Terminal.Gui.App;
using Terminal.Gui.Drawing;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using Xunit;

namespace Gitunia.Tui.Tests.Views.Lists;

/// <summary>What the pane draws when the text of a diff is scrolled sideways (#1528).</summary>
[Trait("Os", "Independent")]
public class DiffScrollDrawTests
{
    private const int Columns = 60;
    private const int Rows = 6;
    private static readonly PaletteTable Table = PaletteTable.For(new PaletteSettings(ColorDepth.TrueColor, false));

    [Fact]
    public void GivenAScrolledDiff_WhenDrawn_ThenTheLineNumbersStayAndTheTextMovesLeft()
    {
        using var headless = new HeadlessApplication();
        var application = headless.Application;
        application.Driver!.SetScreenSize(Columns, Rows);
        using var source = new DiffListSource(GraphGlyphSet.Unicode);
        source.Update(new DiffDocument(
            [new DiffRow(DiffRowKind.Context, "abcdefghijklmnopqrstuvwxyz0123456789", 7, 7, 0)],
            [],
            [],
            [["f"]],
            7));
        using var pane = Show(application, source);
        source.Width = PanePadding.TextWidth(Columns, ScreenPadding.Columns(pane));

        application.LayoutAndDraw(true);
        var before = RowText(application, 0);
        source.ScrollSideways(8);
        application.LayoutAndDraw(true);
        var after = RowText(application, 0);

        Assert.Contains("  7   7  abcdefgh", before, StringComparison.Ordinal);
        Assert.Contains("  7   7  ijklmnop", after, StringComparison.Ordinal);
    }

    private static PaneListView Show(IApplication application, DiffListSource source)
    {
        var pane = new PaneListView { X = 0, Y = 0, Width = Columns, Height = Rows, CanFocus = true, Source = source };
        pane.SetScheme(Palette.BaseScheme(Table));
        var window = new Window { Width = Dim.Fill(), Height = Dim.Fill(), BorderStyle = LineStyle.None };
        window.Add(pane);
        application.Begin(window);
        pane.SetFocus();

        return pane;
    }

    private static string RowText(IApplication application, int row)
    {
        var contents = application.Driver!.Contents!;

        return string.Concat(Enumerable.Range(0, Columns).Select(column => contents[row, column].Grapheme));
    }
}
