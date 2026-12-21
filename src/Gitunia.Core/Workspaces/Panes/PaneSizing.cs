using Gitunia.Core.Workspaces.Tabs;

namespace Gitunia.Core.Workspaces.Panes;

/// <summary>
/// The pane size rules that do not depend on drawing: how wide the sidebar and the detail pane and how tall the bottom
/// strip are for a screen and the sizes the user chose. The resize keys (<see cref="PaneResizeRules"/>) and the layout
/// in the terminal layer share them, so a key never asks for a size the layout would not give.
/// </summary>
public static class PaneSizing
{
    /// <summary>Columns taken by the frame's left and right edges.</summary>
    public const int FrameColumns = 2;

    /// <summary>The first row of the panes below the frame's top edge.</summary>
    public const int GraphTop = 2;

    /// <summary>Narrowest terminal that still shows the sidebar; below it the graph gets the whole width.</summary>
    public const int MinimumWidthWithSidebar = 60;

    /// <summary>Shortest terminal that gives the operation banner a row of its own below the frame; below it the status bar
    /// carries the text and the frame keeps the full height.</summary>
    public const int MinimumHeightWithBanner = 10;

    /// <summary>Shortest terminal that gives the status bar a second row for key hints (#1588); below it (80x24
    /// included) the bar keeps one row.</summary>
    public const int MinimumHeightWithSecondStatusRow = 30;

    /// <summary>Width from which the longest hint row (the graph's) fits in one row, so the status bar needs no
    /// second row.</summary>
    public const int MinimumWidthForOneStatusRow = 190;

    /// <summary>Screens shorter than this have no room for a pane next to a useful graph.</summary>
    public const int MinimumScreenHeight = 14;

    /// <summary>Screens at least this wide show the detail pane and the diff side by side (at least 24 columns of file list and 45 of diff).</summary>
    public const int MinimumWidthForSideBySide = 72;

    /// <summary>Narrowest sidebar the user can drag to.</summary>
    public const int MinimumSidebarWidth = 12;

    /// <summary>Columns that stay for the graph when the sidebar is widened.</summary>
    public const int MinimumGraphWidth = 20;

    /// <summary>Fewest rows of the bottom strip (title row plus two rows).</summary>
    public const int MinimumBottomHeight = 3;

    /// <summary>Rows that stay for the graph when the bottom strip is made taller.</summary>
    public const int MinimumGraphHeight = 4;

    /// <summary>Narrowest detail pane the user can drag to beside a diff.</summary>
    public const int MinimumResizedDetailWidth = 12;

    /// <summary>Columns that stay for the diff when the detail pane is widened.</summary>
    public const int MinimumDiffWidth = 20;

    /// <summary>Narrowest screen that shows the Changes view lists beside the diff; narrower ones show one pane at a time.</summary>
    public const int MinimumWidthForWorkingSideBySide = 80;

    /// <summary>Narrowest file list column the user can drag or key the Changes view to.</summary>
    public const int MinimumWorkingListWidth = 12;

    private const int MinimumAutomaticWorkingListWidth = 24;
    private const int MaximumAutomaticWorkingListWidth = 50;
    private const int MinimumDetailWidth = 24;
    private const int MaximumDetailWidth = 60;
    private const int MinimumPaneHeight = 6;
    private const int MaximumPaneHeight = 16;

    /// <summary>Columns between the frame's left and right edges.</summary>
    public static int InnerWidth(int screenWidth) => Math.Max(0, screenWidth - FrameColumns);

    /// <summary>Rows the operation banner takes between the frame and the status bar: one while an operation shows it and the
    /// screen is tall enough, else none.</summary>
    /// <param name="screenHeight">Terminal rows.</param>
    /// <param name="hasBanner">An operation is in progress.</param>
    public static int BannerRows(int screenHeight, bool hasBanner) =>
        hasBanner && screenHeight >= MinimumHeightWithBanner ? 1 : 0;

    /// <summary>Rows of the status bar: two on a tall, not very wide terminal, where the key hints of one row
    /// would be cut (the upper row is the hint row; the bottom one keeps mode, message and notice and takes its share
    /// of the hints), else one. Depends on the terminal
    /// size alone, so every pane layout and the reducers agree on it without knowing the hints.</summary>
    /// <param name="screenWidth">Terminal columns.</param>
    /// <param name="screenHeight">Terminal rows.</param>
    public static int StatusRows(int screenWidth, int screenHeight) =>
        screenHeight >= MinimumHeightWithSecondStatusRow && screenWidth < MinimumWidthForOneStatusRow ? 2 : 1;

    /// <summary>The height the pane layout works with: the screen's rows less the banner row and the status bar's
    /// second row, so the frame keeps its bottom edge above them (the status bar's first row still counts, as
    /// <see cref="AreaHeight"/> expects).</summary>
    /// <param name="screenWidth">Terminal columns.</param>
    /// <param name="screenHeight">Terminal rows.</param>
    /// <param name="hasBanner">An operation is in progress.</param>
    public static int FrameHeight(int screenWidth, int screenHeight, bool hasBanner) =>
        screenHeight - BannerRows(screenHeight, hasBanner) - (StatusRows(screenWidth, screenHeight) - 1);

    /// <summary>Rows for the graph area: below the top edge and above the bottom edge and the status bar.</summary>
    public static int AreaHeight(int screenHeight) => Math.Max(0, screenHeight - GraphTop - 2);

    /// <summary>Columns of the automatic sidebar (without its divider), 0 when it is hidden.</summary>
    public static int AutomaticSidebarWidth(int screenWidth) =>
        screenWidth < MinimumWidthWithSidebar ? 0 : Math.Clamp(screenWidth / 4, 20, 36);

    /// <summary>Rows of the automatic bottom strip including its title row; 0 when the screen is too short.</summary>
    public static int AutomaticBottomHeight(int screenHeight) =>
        screenHeight < MinimumScreenHeight ? 0 : Math.Clamp(screenHeight / 3, MinimumPaneHeight, MaximumPaneHeight);

    /// <summary>The diff shares the detail pane's strip, so screens too short for that strip cannot open it.</summary>
    public static bool CanOpenDiff(int screenHeight) => AutomaticBottomHeight(screenHeight) > 0;

    /// <summary>
    /// The Changes tab always shows the diff of the selected file beside its file list, and the Files tab the content of
    /// the file under its cursor, as long as the screen has room for both and for the bottom strip.
    /// </summary>
    public static bool ShowsDiffWithChanges(int screenWidth, int screenHeight, BottomTab tab) =>
        tab is BottomTab.Changes or BottomTab.Files
        && screenWidth >= MinimumWidthForSideBySide
        && CanOpenDiff(screenHeight);

    /// <summary>Columns of the automatic detail pane next to an open diff, the whole width without one, 0 when the diff replaces it.</summary>
    public static int AutomaticDetailWidth(int screenWidth, bool isDiffOpen)
    {
        if (!isDiffOpen)
        {
            return InnerWidth(screenWidth);
        }

        return screenWidth < MinimumWidthForSideBySide ? 0 : Math.Clamp(screenWidth / 3, MinimumDetailWidth, MaximumDetailWidth);
    }

    /// <summary>Columns of the detail pane next to an open diff, honouring the user's size.</summary>
    public static int DetailWidth(int screenWidth, bool isDiffOpen, PaneSizes? sizes)
    {
        var automatic = AutomaticDetailWidth(screenWidth, isDiffOpen);
        if (automatic == 0 || !isDiffOpen || sizes?.DetailWidth is not { } wanted)
        {
            return automatic;
        }

        var maximum = Math.Max(MinimumResizedDetailWidth, InnerWidth(screenWidth) - 1 - MinimumDiffWidth);

        return Math.Clamp(wanted, MinimumResizedDetailWidth, maximum);
    }

    /// <summary>Columns of the Changes view file lists beside the diff, honouring the user's size; 0 while the screen is too narrow for both.</summary>
    /// <param name="screenWidth">Terminal columns.</param>
    /// <param name="wanted">The width the user set, null for automatic.</param>
    public static int WorkingListWidth(int screenWidth, int? wanted)
    {
        if (screenWidth < MinimumWidthForWorkingSideBySide)
        {
            return 0;
        }

        var inner = InnerWidth(screenWidth);
        if (wanted is not { } width)
        {
            return Math.Clamp(inner / 3, MinimumAutomaticWorkingListWidth, MaximumAutomaticWorkingListWidth);
        }

        var maximum = Math.Max(MinimumWorkingListWidth, inner - 1 - MinimumDiffWidth);

        return Math.Clamp(width, MinimumWorkingListWidth, maximum);
    }

    /// <summary>Columns of the sidebar list (without its divider), honouring the user's size; 0 while the screen is too narrow for it.</summary>
    public static int SidebarWidth(int screenWidth, PaneSizes? sizes)
    {
        var automatic = AutomaticSidebarWidth(screenWidth);
        if (automatic == 0 || sizes?.SidebarWidth is not { } wanted)
        {
            return automatic;
        }

        var maximum = Math.Max(MinimumSidebarWidth, InnerWidth(screenWidth) - 1 - MinimumGraphWidth);

        return Math.Clamp(wanted, MinimumSidebarWidth, maximum);
    }

    /// <summary>Rows of the bottom strip including its title row, honouring the user's size; 0 while the screen is too short for it.</summary>
    public static int BottomHeight(int screenHeight, PaneSizes? sizes)
    {
        var automatic = AutomaticBottomHeight(screenHeight);
        if (automatic == 0 || sizes?.BottomHeight is not { } wanted)
        {
            return automatic;
        }

        var maximum = Math.Max(MinimumBottomHeight, AreaHeight(screenHeight) - MinimumGraphHeight);

        return Math.Clamp(wanted, MinimumBottomHeight, maximum);
    }
}
