using Gitunia.Core.Config;
using Gitunia.Core.Config.Models;
using Gitunia.Core.Keymap;
using Gitunia.Core.Settings.Models;
using Gitunia.Core.Themes;
using Gitunia.Git.Diff.Models;

namespace Gitunia.Core.Settings;

/// <summary>
/// Every setting the screen offers, as data. The screen, the writer and the docs table are generated from or checked
/// against this list; a later option adds one row here (and its row in the table of <c>docs/internal/ux-settings.md</c>).
/// </summary>
public static class SettingsRegistry
{
    /// <summary>The id of the theme setting.</summary>
    public const string ThemeId = "theme";

    /// <summary>The id of the contrast setting of <c>theme = auto</c>.</summary>
    public const string ContrastId = "contrast";

    /// <summary>The id of the label caps setting.</summary>
    public const string LabelCapsId = "label-caps";

    /// <summary>The id of the graph line style setting.</summary>
    public const string LaneStyleId = "lane-style";

    /// <summary>The id of the setting of the <c>Uncommitted changes</c> row (#1574).</summary>
    public const string UncommittedRowId = "uncommitted-row";

    /// <summary>The id of the which-key popup setting.</summary>
    public const string WhichKeyId = "hints-which-key";

    /// <summary>The id of the status bar hints setting.</summary>
    public const string StatusBarHintsId = "hints-status-bar";

    /// <summary>The id of the command level setting (#839).</summary>
    public const string CommandLevelId = "command-level";

    /// <summary>The id of the copy on select setting.</summary>
    public const string CopyOnSelectId = "copy-on-select";

    /// <summary>The id of the update check setting (#1292).</summary>
    public const string UpdateCheckId = "update-check";

    /// <summary>The id of the background fetch setting (#1509).</summary>
    public const string AutoFetchId = "auto-fetch";

    /// <summary>The id of the background fetch interval setting (#1509).</summary>
    public const string AutoFetchMinutesId = "auto-fetch-minutes";

    /// <summary>The id of the diff word wrap default (#1527).</summary>
    public const string DiffWrapId = "diff-wrap";

    /// <summary>The id of the diff side by side default (#1527).</summary>
    public const string DiffSplitId = "diff-split";

    /// <summary>The id of the diff ignore whitespace default (#1527).</summary>
    public const string DiffIgnoreWhitespaceId = "diff-ignore-whitespace";

    /// <summary>The id of the diff whitespace marks default (#1527).</summary>
    public const string DiffShowWhitespaceId = "diff-show-whitespace";

    /// <summary>The id of the diff context lines default (#1527).</summary>
    public const string DiffContextId = "diff-context";

    /// <summary>The id of the tab branch setting.</summary>
    public const string ShowBranchId = "tabs-show-branch";

    /// <summary>The id of the scan roots setting.</summary>
    public const string ScanRootsId = "scan-roots";

    /// <summary>The id of the session reload setting (#1546).</summary>
    public const string ReloadSessionId = "reload-session";

    /// <summary>The id of the current directory setting (#1546).</summary>
    public const string OpenCurrentDirectoryId = "open-current-directory";

    /// <summary>The id of the read-only key reference.</summary>
    public const string KeyReferenceId = "key-reference";

    /// <summary>The id of the row that opens the config file in the editor.</summary>
    public const string OpenConfigId = "open-config";

    /// <summary>The settings in the order they are listed inside a category.</summary>
    public static IReadOnlyList<SettingDefinition> All { get; } =
    [
        new SettingDefinition(
            ThemeId,
            SettingCategory.Appearance,
            "Theme",
            SettingControl.Choice,
            ["theme"],
            "The colours of the interface: auto takes the terminal's own colours, "
                + "the rest are theme files. The cursor previews, Enter keeps, Esc restores.",
            ThemeChoice.AutoName,
            [ThemeChoice.AutoName, .. BuiltInThemes.Names]),
        new SettingDefinition(
            ContrastId,
            SettingCategory.Appearance,
            "Auto theme contrast",
            SettingControl.Choice,
            ["contrast"],
            "Only for theme auto: terminal keeps the colours as the terminal has them, readable raises them "
                + "to 4.5:1, high to about 7:1. Enter keeps, Esc restores.",
            ContrastLevels.TerminalName,
            [.. ContrastLevels.Names]),
        new SettingDefinition(
            LabelCapsId,
            SettingCategory.Appearance,
            "Branch label caps",
            SettingControl.Choice,
            ["labelCaps"],
            "The ends of the branch labels in the graph: none is a plain box, rounded and angled draw Powerline "
                + "caps and need a Nerd Font or Powerline-patched font.",
            "rounded",
            ["none", "rounded", "angled"]),
        new SettingDefinition(
            LaneStyleId,
            SettingCategory.Appearance,
            "Graph line style",
            SettingControl.Choice,
            ["laneStyle"],
            "How the lines of the commit graph are drawn: light (rounded corners) or heavy (thick lines, square "
                + "corners).",
            "light",
            ["light", "heavy"]),
        new SettingDefinition(
            UncommittedRowId,
            SettingCategory.Appearance,
            "Uncommitted changes row",
            SettingControl.Toggle,
            ["showUncommittedRow"],
            "A row above the history graph while the worktree has changes; it opens the Changes view. "
                + "<space>s opens it either way.",
            "on",
            []),
        new SettingDefinition(
            ScanRootsId,
            SettingCategory.Repositories,
            "Scan roots",
            SettingControl.PathList,
            ["scanRoots"],
            "The folders the repository picker scans for repositories. An empty list turns the scan off.",
            "the conventional folders",
            []),
        new SettingDefinition(
            ReloadSessionId,
            SettingCategory.Repositories,
            "Reload last session on startup",
            SettingControl.Toggle,
            ["reloadSession"],
            "Off: no saved tabs or commit drafts at the next start. Recents and pins stay.",
            "on",
            []),
        new SettingDefinition(
            OpenCurrentDirectoryId,
            SettingCategory.Repositories,
            "Open the current working directory on startup",
            SettingControl.Toggle,
            ["openCurrentDirectory"],
            "A start without a path opens the repository you are in. Applies at next start.",
            "off",
            []),
        new SettingDefinition(
            AutoFetchId,
            SettingCategory.Git,
            "Fetch in the background",
            SettingControl.Toggle,
            ["autoFetch"],
            "The tab you are looking at fetches the remote of its current branch on a timer, so new commits show up "
                + "without <space>f. It never asks for a password, skips a round while anything else runs in the tab, "
                + "backs off when the network fails, pauses while the terminal is unfocused and never touches other tabs.",
            "on",
            []),
        new SettingDefinition(
            AutoFetchMinutesId,
            SettingCategory.Git,
            "Background fetch interval (minutes)",
            SettingControl.Number,
            ["autoFetchMinutes"],
            "The minutes between two background fetches of the active tab (1 to 120).",
            "5",
            [],
            ConfigOptions.MinimumAutoFetchMinutes,
            ConfigOptions.MaximumAutoFetchMinutes),
        new SettingDefinition(
            DiffWrapId,
            SettingCategory.Diff,
            "Word wrap",
            SettingControl.Toggle,
            ["diff", "wrap"],
            "A diff starts with long lines wrapped over several screen lines. A change made in a diff is remembered "
                + "for that repository and wins over this default there (<space>vr resets it).",
            "off",
            []),
        new SettingDefinition(
            DiffSplitId,
            SettingCategory.Diff,
            "Side by side",
            SettingControl.Toggle,
            ["diff", "split"],
            "A diff starts as old and new side by side (only where the pane is wide enough). A repository's own "
                + "choice wins.",
            "off",
            []),
        new SettingDefinition(
            DiffIgnoreWhitespaceId,
            SettingCategory.Diff,
            "Ignore whitespace changes",
            SettingControl.Toggle,
            ["diff", "ignoreWhitespace"],
            "A diff starts without the changes that only differ in whitespace (git -w). A repository's own choice wins.",
            "off",
            []),
        new SettingDefinition(
            DiffShowWhitespaceId,
            SettingCategory.Diff,
            "Show whitespace marks",
            SettingControl.Toggle,
            ["diff", "showWhitespace"],
            "A diff starts with tabs, spaces and carriage returns drawn as marks. A repository's own choice wins.",
            "off",
            []),
        new SettingDefinition(
            DiffContextId,
            SettingCategory.Diff,
            "Context lines",
            SettingControl.Number,
            ["diff", "context"],
            "The lines of context a diff starts with around each change (0 to 999). A repository's own choice wins.",
            "3",
            [],
            0,
            DiffOptions.MaximumContextLines,
            DiffOptions.ContextStep),
        new SettingDefinition(
            ShowBranchId,
            SettingCategory.Tabs,
            "Show branch in tab name",
            SettingControl.Toggle,
            ["tabs", "showBranch"],
            "Tab chips show the checked-out branch after the name. It makes the tabs long.",
            "off",
            []),
        new SettingDefinition(
            UpdateCheckId,
            SettingCategory.Updates,
            "Check for updates",
            SettingControl.Toggle,
            ["updateCheck"],
            "Once a day Gitunia asks GitHub for the latest release and the status bar says when a newer one exists. "
                + "Nothing is sent but the User-Agent. The GITUNIA_NO_UPDATE_CHECK environment variable turns it off too.",
            "on",
            []),
        new SettingDefinition(
            WhichKeyId,
            SettingCategory.Keys,
            "Which-key popup",
            SettingControl.Choice,
            ["hints", "whichKey"],
            "The popup that lists the continuations of a pending chord after a short wait. Off hides only the popup: "
                + "every key still works, and ? and : stay.",
            "on",
            ["on", "off"]),
        new SettingDefinition(
            StatusBarHintsId,
            SettingCategory.Keys,
            "Status bar hints",
            SettingControl.Choice,
            ["hints", "statusBar"],
            "The key hints in the status bar: full adds the focused pane's keys, minimal keeps only "
                + "? help, : commands and q quit, off shows none.",
            "full",
            ["full", "minimal", "off"]),
        new SettingDefinition(
            CommandLevelId,
            SettingCategory.Keys,
            "Command level",
            SettingControl.Choice,
            ["commandLevel"],
            "Which commands help, the palette, which-key, the actions menus and the status bar hints list: "
                + "everyday, advanced adds the less frequent ones, advanced+ lists all. Hidden commands still work. "
                + "<space>* cycles the level.",
            "everyday",
            [.. CommandLevels.Names]),
        new SettingDefinition(
            CopyOnSelectId,
            SettingCategory.Keys,
            "Copy on select",
            SettingControl.Toggle,
            ["copyOnSelect"],
            "A selection made with the mouse (a drag, a double or triple click) is copied to the clipboard when you "
                + "let go; the highlight stays and y or Ctrl-c copies it again. Needs a terminal with OSC 52.",
            "on",
            []),
        new SettingDefinition(
            KeyReferenceId,
            SettingCategory.KeyMapping,
            "Key reference",
            SettingControl.KeyReference,
            [],
            "Every key of the running keymap, defaults and your keys entries, by view. Read-only: Enter on a key "
                + "shows the config.json entry that binds it again.",
            string.Empty,
            []),
        new SettingDefinition(
            OpenConfigId,
            SettingCategory.ConfigFile,
            "Open config.json in $EDITOR",
            SettingControl.Action,
            [],
            "Opens the file in $VISUAL or $EDITOR. The settings are read again when the editor closes; "
                + "key bindings apply after a restart.",
            string.Empty,
            []),
    ];

    /// <summary>The settings with the theme options replaced by auto and the given theme names.</summary>
    /// <param name="themeNames">The names of all theme files on offer (built-in and the user's).</param>
    public static IReadOnlyList<SettingDefinition> WithThemes(IEnumerable<string> themeNames)
    {
        var choices = new[] { ThemeChoice.AutoName }.Concat(themeNames).ToArray();

        return [.. All.Select(definition => WithChoices(definition, choices))];
    }

    /// <summary>The title of a category in the categories column.</summary>
    /// <param name="category">The category.</param>
    public static string TitleOf(SettingCategory category) => category switch
    {
        SettingCategory.Appearance => "Appearance",
        SettingCategory.Keys => "Keys",
        SettingCategory.KeyMapping => "Key mapping",
        SettingCategory.Repositories => "Repositories",
        SettingCategory.Git => "Git",
        SettingCategory.Tabs => "Tabs",
        SettingCategory.Diff => "Diff",
        SettingCategory.Updates => "Updates",
        _ => "Config file",
    };

    private static SettingDefinition WithChoices(SettingDefinition definition, string[] choices)
    {
        if (definition.Id != ThemeId)
        {
            return definition;
        }

        return definition with { Choices = choices };
    }
}
