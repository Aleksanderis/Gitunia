using System.Collections.Immutable;
using Gitunia.Core.DiffPane;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;

namespace Gitunia.Core.Config.Models;

/// <summary>The plain options of the config file, after validation.</summary>
/// <param name="ShowBranchInTab">Whether the tab shows the checked-out branch.</param>
/// <param name="ScanRoots">The folders the repository picker scans, null for the conventional ones.</param>
/// <param name="WatchFiles">Live file watching instead of polling; read at startup only.</param>
/// <param name="LabelCaps">The ends of the branch label chips in the graph; applied at once.</param>
/// <param name="WhichKeyPopup">Whether a pending chord opens the which-key popup (<c>hints.whichKey</c>); applied at once.</param>
/// <param name="StatusBarHints">How many key hints the status bar shows (<c>hints.statusBar</c>); applied at once.</param>
/// <param name="CommandLevel">
/// Which commands the help, palette, which-key, menus and hints list (<c>commandLevel</c>, #839); applied at once.
/// </param>
/// <param name="CopyOnSelect">Whether a mouse selection is copied to the clipboard when it is made (<c>copyOnSelect</c>); applied at once.</param>
/// <param name="UpdateCheck">Whether the app looks for a newer release once a day (<c>updateCheck</c>, #1292); applied at once.</param>
/// <param name="LaneStyle">How the lines of the commit graph are drawn (<c>laneStyle</c>); applied at once.</param>
/// <param name="AutoFetch">Whether the active tab fetches in the background (<c>autoFetch</c>, #1509); applied at once.</param>
/// <param name="AutoFetchMinutes">The minutes between two background fetches (<c>autoFetchMinutes</c>, #1509); applied at once.</param>
public sealed record ConfigOptions(bool ShowBranchInTab, ImmutableArray<string>? ScanRoots, bool WatchFiles = false,
    LabelCapStyle LabelCaps = LabelCapStyle.Rounded, bool WhichKeyPopup = true,
    StatusBarHintMode StatusBarHints = StatusBarHintMode.Full, CommandLevel CommandLevel = CommandLevels.Default,
    bool CopyOnSelect = true, bool UpdateCheck = true, LaneStyle LaneStyle = LaneStyle.Light,
    bool AutoFetch = true, int AutoFetchMinutes = ConfigOptions.DefaultAutoFetchMinutes)
{
    /// <summary>The contrast of <c>theme = auto</c> (<c>contrast</c>); applied at once.</summary>
    public ContrastLevel Contrast { get; init; }

    /// <summary>Whether the tabs of the last run come back (<c>reloadSession</c>, #1546); read at startup only.</summary>
    public bool ReloadSession { get; init; } = true;

    /// <summary>
    /// Whether a start without a path opens the repository of the current directory (<c>openCurrentDirectory</c>,
    /// #1546); read at startup only.
    /// </summary>
    public bool OpenCurrentDirectory { get; init; }

    /// <summary>
    /// Whether the history shows the <c>Uncommitted changes</c> row of a dirty worktree (<c>showUncommittedRow</c>,
    /// #1574).
    /// </summary>
    public bool ShowUncommittedRow { get; init; } = true;

    /// <summary>The minutes between background fetches when the file sets nothing.</summary>
    public const int DefaultAutoFetchMinutes = 5;

    /// <summary>The fewest minutes between background fetches.</summary>
    public const int MinimumAutoFetchMinutes = 1;

    /// <summary>The most minutes between background fetches.</summary>
    public const int MaximumAutoFetchMinutes = 120;

    /// <summary>What a diff starts with (<c>diff</c> object); a tab takes it unless the repository remembers its own.</summary>
    public DiffViewPrefs DiffView { get; init; } = DiffViewPrefs.Default;

    /// <summary>What applies when the file sets nothing.</summary>
    public static ConfigOptions Default { get; } = new(false, null);
}
