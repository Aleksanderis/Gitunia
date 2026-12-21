using Gitunia.Core.Workspaces.Panes;
using Gitunia.Tui.Rendering.Panes;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Screen;

/// <summary>
/// Where things sit on the screen: the tab row, then the frame (a top edge row, the panes, a bottom edge row), the
/// operation banner row while an operation runs, and the status bar.
/// Shared by the views and the text frame. Every pane is a box (see <see cref="FrameGrid"/>): the first and last column and
/// the edge rows belong to the frame, and a pane's text is padded by <see cref="PanePadding.Columns"/> columns inside its box.
/// </summary>
public static class ScreenLayout
{
    public const int TabRow = 0;

    /// <summary>The row of the frame's top edge; the sidebar and graph titles sit on it.</summary>
    public const int FrameTop = 1;

    /// <summary>The first row of the panes below the frame's top edge.</summary>
    public const int GraphTop = PaneSizing.GraphTop;

    /// <summary>Columns taken by the frame's left and right edges.</summary>
    public const int FrameColumns = PaneSizing.FrameColumns;

    /// <summary>Shortest terminal that gives the operation banner a row of its own; below it the status bar carries the
    /// text and the frame keeps the full height.</summary>
    public const int MinimumHeightWithBanner = PaneSizing.MinimumHeightWithBanner;

    /// <summary>Narrowest terminal that still shows the sidebar; below it the graph gets the whole width.</summary>
    public const int MinimumWidthWithSidebar = PaneSizing.MinimumWidthWithSidebar;

    /// <summary>Columns of the sidebar (between the left edge and the divider) on a screen of <paramref name="screenWidth"/> columns, 0 when it is hidden.</summary>
    public static int SidebarWidth(int screenWidth) => PaneSizing.AutomaticSidebarWidth(screenWidth);

    /// <summary>First column of the graph: after the left edge, the sidebar and its divider.</summary>
    public static int GraphLeft(int screenWidth) => SidebarWidth(screenWidth) is var sidebar and > 0 ? sidebar + 2 : 1;

    /// <summary>Columns between the frame's left and right edges.</summary>
    public static int InnerWidth(int screenWidth) => PaneSizing.InnerWidth(screenWidth);

    /// <summary>Rows for the graph in a screen of <paramref name="screenHeight"/> rows: below the top edge and above the bottom edge and the status bar.</summary>
    public static int GraphHeight(int screenHeight) => PaneSizing.AreaHeight(screenHeight);

    /// <summary>Rows the operation banner takes between the frame and the status bar: one or none.</summary>
    public static int BannerRows(int screenHeight, bool hasBanner) => PaneSizing.BannerRows(screenHeight, hasBanner);

    /// <summary>The height the frame and its panes are laid out in: the screen less the banner row and the status bar's second row. Every pane rectangle,
    /// hit test and list viewport derives from it.</summary>
    public static int FrameHeight(int screenWidth, int screenHeight, bool hasBanner) =>
        PaneSizing.FrameHeight(screenWidth, screenHeight, hasBanner);

    /// <summary>Rows of the status bar: one, or two when the key hints need a second row (<see cref="PaneSizing.StatusRows"/>).</summary>
    public static int StatusRows(int screenWidth, int screenHeight) => PaneSizing.StatusRows(screenWidth, screenHeight);

    /// <summary>The row of the frame's bottom edge in a frame of <paramref name="frameHeight"/> rows (<see cref="FrameHeight"/>).</summary>
    public static int FrameBottom(int frameHeight) => Math.Max(0, frameHeight - 2);

    /// <summary>The row of the banner, between the frame's bottom edge and the status bar; meaningful while <see cref="BannerRows"/> is 1.</summary>
    public static int BannerRow(int screenWidth, int screenHeight) =>
        Math.Max(0, screenHeight - 1 - StatusRows(screenWidth, screenHeight));

    /// <summary>The first row of the status bar; its second row, when there is one, is the last row of the screen.</summary>
    public static int StatusRow(int screenWidth, int screenHeight) =>
        Math.Max(0, screenHeight - StatusRows(screenWidth, screenHeight));
}
