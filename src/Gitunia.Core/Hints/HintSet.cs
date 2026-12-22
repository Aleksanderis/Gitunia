using System.Collections.Immutable;
using Gitunia.Core.Keymap;
using Gitunia.Core.Text;
using static Gitunia.Core.Hints.SharedHints;

namespace Gitunia.Core.Hints;

/// <summary>
/// The key hints the status bar shows for the focused pane and for the repository picker. A list is in order of
/// usefulness: help, commands and quit (<see cref="IsPinned"/>) are always shown, the others fill the room that is
/// left, the earlier ones first (#1588).
/// </summary>
public static partial class HintSet
{
    private static readonly ImmutableArray<KeyHint> Pinned =
    [
        new("?", "help", [ActionIds.HelpShow]),
        new(":", "commands", [ActionIds.PaletteOpen]),
        new("q", "quit", [ActionIds.AppQuit]),
    ];

    private const string ConflictEditorLabel = "conflict editor";

    private const string MergetoolLabel = "mergetool";

    private static readonly KeyHint ConflictEditorHint = new(
        "<space>gr",
        ConflictEditorLabel,
        [ActionIds.ConflictOpen]);

    // For a conflicted file the editor refuses (delete/modify and the like): the mergetool is the way (#742).
    private static readonly KeyHint ConflictMergetoolHint = new(
        "<space>em",
        MergetoolLabel,
        [ActionIds.ToolMergetool]);

    // Ctrl-h/j/k/l move between panes in every view; bare h/j/k/l act inside the pane (ux.md, "Moving focus").
    private static readonly KeyHint PaneMove = new(
        "Ctrl-hjkl/←↓↑→",
        "pane",
        [
            ActionIds.PaneFocusLeft,
            ActionIds.PaneFocusDown,
            ActionIds.PaneFocusUp,
            ActionIds.PaneFocusRight,
            ActionIds.PaneFocusLeft,
            ActionIds.PaneFocusDown,
            ActionIds.PaneFocusUp,
            ActionIds.PaneFocusRight,
        ]);

    // The leader key: the which-key popup lists what follows it (#1588). A chord group, so no action.
    private static readonly KeyHint WhichKeyMenu = new("<space>", "menu", []);

    private static readonly KeyHint DetailFold = new(
        "h/l/←/→",
        "close/open",
        [ActionIds.DetailCollapse, ActionIds.DetailExpand, ActionIds.DetailCollapse, ActionIds.DetailExpand]);

    private static readonly KeyHint WorkingTreeFold = new(
        "h/l/←/→",
        "close/open",
        [
            ActionIds.WorkingTreeCollapse,
            ActionIds.WorkingTreeExpand,
            ActionIds.WorkingTreeCollapse,
            ActionIds.WorkingTreeExpand,
        ]);

    private static readonly KeyHint DiffSideways = new(
        "h/l/←/→",
        "scroll",
        [ActionIds.DiffScrollLeft, ActionIds.DiffScrollRight, ActionIds.DiffScrollLeft, ActionIds.DiffScrollRight]);

    // A hint without actions names a chord group (the which-key popup lists its continuations): the test checks the
    // keymap binds something below the prefix instead of one action per key.
    private static readonly KeyHint ViewOptions = new("<space>v", "view options", []);

    private static readonly ImmutableArray<KeyHint> Graph =
    [
        .. Pinned,
        ListMove,
        WhichKeyMenu,
        new("<space>s", "Changes view", [ActionIds.WorkingTreeToggle]),
        PaneMove,
        new("gg/G", "top/end", [ActionIds.ListTop, ActionIds.ListBottom]),
        new("Ctrl-d/u", "page", [ActionIds.ListHalfPageDown, ActionIds.ListHalfPageUp]),
        new("<space>h", "HEAD", [ActionIds.GraphJumpToHead]),
        new("<space>j", "quick jump", [ActionIds.QuickJump]),
        new("Ctrl-t", "repositories", [ActionIds.PickerOpen]),
    ];

    private static readonly ImmutableArray<KeyHint> GraphComparing =
    [
        .. Pinned,
        new("<space>=", "move mark", [ActionIds.GraphCompare]),
        new("Esc", HintVerb.Cancel, [ActionIds.Cancel]),
        .. Graph.Skip(Pinned.Length),
    ];

    private static readonly ImmutableArray<KeyHint> Sidebar =
    [
        .. Pinned,
        ListMove,
        new("l/→/Enter", "expand", [ActionIds.SidebarExpand, ActionIds.SidebarExpand, ActionIds.SidebarActivate]),
        new("h/←", "collapse", [ActionIds.SidebarCollapse, ActionIds.SidebarCollapse]),
        PaneMove,
        new("/", "filter", [ActionIds.SidebarFilter]),
        new("<space>s", "Changes view", [ActionIds.WorkingTreeToggle]),
        new("Ctrl-t", "repositories", [ActionIds.PickerOpen]),
    ];

    private static readonly ImmutableArray<KeyHint> Detail =
    [
        .. Pinned,
        ListMove,
        new("Enter", HintVerb.Open, [ActionIds.DetailOpenDiff]),
        DetailFold,
        PaneMove,
        new("]/[", "tabs", [ActionIds.DetailNextTab, ActionIds.DetailPreviousTab]),
        new("Esc", HintVerb.Back, [ActionIds.NavigateBack]),
        new("<space>s", "Changes view", [ActionIds.WorkingTreeToggle]),
        new("<space>H", "file history", [ActionIds.FileHistoryOpen]),
        new("<space>gb", "blame", [ActionIds.BlameOpen]),
        new("<space>j", "quick jump", [ActionIds.QuickJump]),
    ];

    private static readonly ImmutableArray<KeyHint> DetailChanges =
    [
        .. Detail,
        new("za", "close/open", [ActionIds.DetailToggleFolder]),
        ViewOptions,
    ];

    private static readonly ImmutableArray<KeyHint> Diff =
    [
        .. Pinned,
        ListMove,
        new("]c/[c", "hunk", [ActionIds.DiffNextHunk, ActionIds.DiffPreviousHunk]),
        DiffSideways,
        PaneMove,
        new("/", "search", [ActionIds.DiffSearchOpen]),
        new("]f/[f", "file", [ActionIds.DiffNextFile, ActionIds.DiffPreviousFile]),
        ViewOptions,
        new("Esc", HintVerb.Back, [ActionIds.NavigateBack]),
        new("<space>L", "line history", [ActionIds.LineHistoryOpen]),
        new("<space>j", "quick jump", [ActionIds.QuickJump]),
    ];

    private static readonly ImmutableArray<KeyHint> FileContent =
    [
        .. Pinned,
        ListMove,
        new("/", "search", [ActionIds.DiffSearchOpen]),
        DiffSideways,
        PaneMove,
        new("Esc", HintVerb.Back, [ActionIds.NavigateBack]),
        new("<space>j", "quick jump", [ActionIds.QuickJump]),
        new("<space>vw", "wrap", [ActionIds.DiffToggleWrap]),
        new("y", "copy line", [ActionIds.DiffCopyLine]),
        new("Y", "copy file", [ActionIds.DiffCopyFile]),
    ];

    private static readonly KeyHint PaneJumps = new(
        "<space>1/2/3/4",
        "panes",
        [
            ActionIds.WorkingTreeFocusUnstaged,
            ActionIds.WorkingTreeFocusStaged,
            ActionIds.WorkingTreeFocusDiff,
            ActionIds.WorkingTreeFocusMessage,
        ]);

    private static readonly ImmutableArray<KeyHint> WorkingDiffCommon =
    [
        new("]c/[c", "change", [ActionIds.DiffNextHunk, ActionIds.DiffPreviousHunk]),
        DiffSideways,
        PaneMove,
        new("/", "search", [ActionIds.DiffSearchOpen]),
        new("Esc", HintVerb.Back, [ActionIds.NavigateBack]),
        ViewOptions,
        new("<space>L", "line history", [ActionIds.LineHistoryOpen]),
        new("<space>j", "quick jump", [ActionIds.QuickJump]),
        PaneJumps,
    ];

    private static readonly ImmutableArray<KeyHint> WorkingUnstagedDiff =
    [
        .. Pinned,
        ListMove,
        new("<space>a", "stage change", [ActionIds.WorkingTreeStage]),
        new("v", "select lines", [ActionIds.VisualToggle]),
        new("<space>d", "discard", [ActionIds.WorkingTreeDiscard]),
        .. WorkingDiffCommon,
    ];

    private static readonly ImmutableArray<KeyHint> WorkingStagedDiff =
    [
        .. Pinned,
        ListMove,
        new("<space>u", "unstage change", [ActionIds.WorkingTreeUnstage]),
        new("v", "select lines", [ActionIds.VisualToggle]),
        .. WorkingDiffCommon,
    ];

    private static readonly ImmutableArray<KeyHint> WorkingUnstaged =
    [
        .. Pinned,
        ListMove,
        new("<space>a", "stage", [ActionIds.WorkingTreeStage]),
        new("Enter", HintVerb.Open, [ActionIds.WorkingTreeOpenDiff]),
        WorkingTreeFold,
        PaneMove,
        new("<space>c", "message", [ActionIds.WorkingTreeWriteMessage]),
        new("<space>d", "discard", [ActionIds.WorkingTreeDiscard]),
        new("<space>A", "stage all", [ActionIds.WorkingTreeStageAll]),
        new("<space>i", "ignore", [ActionIds.WorkingTreeIgnore]),
        new("<space>H", "file history", [ActionIds.FileHistoryOpen]),
        new("<space>gb", "blame", [ActionIds.BlameOpen]),
        new("<space>j", "quick jump", [ActionIds.QuickJump]),
        PaneJumps,
    ];

    // The cursor is on a conflicted file: the editor is the first pane hint, so a narrow bar cuts the others (#742).
    private static readonly ImmutableArray<KeyHint> WorkingUnstagedConflict =
    [
        .. Pinned,
        new("Enter", ConflictEditorLabel, [ActionIds.WorkingTreeOpenDiff]),
        .. WorkingUnstaged.Skip(Pinned.Length).Where(hint => hint.Keys != "Enter"),
    ];

    private static readonly ImmutableArray<KeyHint> WorkingUnstagedDiffConflict =
    [
        .. Pinned,
        ConflictEditorHint,
        .. WorkingUnstagedDiff.Skip(Pinned.Length),
    ];

    private static readonly ImmutableArray<KeyHint> WorkingUnstagedRefused =
    [
        .. Pinned,
        ConflictMergetoolHint,
        .. WorkingUnstaged.Skip(Pinned.Length).Where(hint => hint.Description != "diff"),
    ];

    private static readonly ImmutableArray<KeyHint> WorkingUnstagedDiffRefused =
    [
        .. Pinned,
        ConflictMergetoolHint,
        .. WorkingUnstagedDiff.Skip(Pinned.Length),
    ];

    private static readonly ImmutableArray<KeyHint> WorkingStaged =
    [
        .. Pinned,
        ListMove,
        new("<space>u", "unstage", [ActionIds.WorkingTreeUnstage]),
        new("Enter", HintVerb.Open, [ActionIds.WorkingTreeOpenDiff]),
        WorkingTreeFold,
        PaneMove,
        new("<space>c", "message", [ActionIds.WorkingTreeWriteMessage]),
        new("<space>U", "unstage all", [ActionIds.WorkingTreeUnstageAll]),
        new("<space>H", "file history", [ActionIds.FileHistoryOpen]),
        new("<space>gb", "blame", [ActionIds.BlameOpen]),
        new("<space>j", "quick jump", [ActionIds.QuickJump]),
        PaneJumps,
    ];

    private static readonly ImmutableArray<KeyHint> WorkingMessage =
    [
        .. Pinned,
        new("i", "write", [ActionIds.WorkingTreeEditMessage]),
        new("v", "select", [ActionIds.EditorSelect]),
        new("yy", "copy line", [ActionIds.EditorCopyLine]),
        PaneMove,
        PaneJumps,
        new("<space>c", "commit", [ActionIds.WorkingTreeCommit]),
        new("Alt-s/Alt-n/Alt-a", "options", [ActionIds.WorkingTreeToggleSignOff, ActionIds.WorkingTreeToggleNoVerify, ActionIds.WorkingTreeToggleAmend]),
        new("<space>ec", "$EDITOR", [ActionIds.ToolCommitEditor]),
    ];

    // What every text editor says while it is typed in; the host's own keys follow.
    private static readonly ImmutableArray<KeyHint> TextTyping =
    [
        new("Ctrl-c", "copy", [ActionIds.EditorCopy]),
        new("Ctrl-x", "cut", [ActionIds.EditorCut]),
        new("Ctrl-v", "paste", [ActionIds.EditorPaste]),
        new("Ctrl-z", "undo", [ActionIds.EditorUndo]),
        new("Esc", HintVerb.Done, [ActionIds.Cancel]),
    ];

    // A Normal mode selection in a text editor.
    private static readonly ImmutableArray<KeyHint> TextSelecting =
    [
        new("y", "copy", [ActionIds.EditorCopy]),
        new("d", "cut", [ActionIds.EditorCut]),
        new("p", "paste over", [ActionIds.EditorPaste]),
        new("v", "end selection", [ActionIds.EditorSelect]),
        new("Esc", HintVerb.Cancel, [ActionIds.Cancel]),
    ];

    private static readonly ImmutableArray<KeyHint> MessageEditing =
    [
        .. TextTyping,
        new("Ctrl-g", HintVerb.Commit, [ActionIds.WorkingTreeCommit]),
        new("Alt-s/Alt-n/Alt-a", "options", [ActionIds.WorkingTreeToggleSignOff, ActionIds.WorkingTreeToggleNoVerify, ActionIds.WorkingTreeToggleAmend]),
    ];

    private static readonly ImmutableArray<KeyHint> Palette =
    [
        new(
            "↓/↑/Ctrl-j/k",
            HintVerb.Move,
            [ActionIds.PaletteNext, ActionIds.PalettePrevious, ActionIds.PaletteNext, ActionIds.PalettePrevious]),
        new("Enter", HintVerb.Run, [ActionIds.CommandExecute]),
        new("Esc", HintVerb.Close, [ActionIds.Cancel]),
    ];

    private static readonly ImmutableArray<KeyHint> Confirm =
    [
        new("y", "yes, do it", [ActionIds.ConfirmYes]),
        new("n/Esc", HintVerb.Cancel, [ActionIds.ConfirmNo, ActionIds.Cancel]),
    ];

    private static readonly ImmutableArray<KeyHint> Blame =
    [
        new("Enter", HintVerb.Select, [ActionIds.BlameShowCommit], HintVerb.Select),
        new("Alt-p", "parent", [ActionIds.BlameParent], "blame parent"),
        new("<space>H", "history", [ActionIds.FileHistoryOpen], "history"),
        new(
            "<space>L",
            "line history",
            [ActionIds.LineHistoryOpen],
            "line history"),
        ViewOptions with { ChipLabel = string.Empty },
        new("/", "search", [ActionIds.SearchOpen]),
        new("n/N", "next/prev", [ActionIds.SearchNext, ActionIds.SearchPrevious]),
        new("Esc", HintVerb.Close, [ActionIds.NavigateBack]),
    ];

    private static readonly ImmutableArray<KeyHint> BlameStepped =
    [
        .. Blame.Take(Blame.Length - 1),
        new("Esc", HintVerb.Back, [ActionIds.NavigateBack]),
    ];

    private static readonly ImmutableArray<KeyHint> FileHistory =
    [
        new(
            "Enter",
            HintVerb.Select,
            [ActionIds.FileHistorySelectCommit],
            $"{HintVerb.Select} commit"),
        new("J/K", HintVerb.Scroll, [ActionIds.DiffScrollDown, ActionIds.DiffScrollUp]),
        new("Esc", HintVerb.Close, [ActionIds.NavigateBack]),
    ];

    private static readonly ImmutableArray<KeyHint> Reflog =
    [
        new(
            "Enter",
            HintVerb.Select,
            [ActionIds.ReflogSelectCommit],
            HintVerb.Select),
        new("/", "search", [ActionIds.SearchOpen]),
        new("<space>l", "ref", [ActionIds.ReflogOpen]),
        new("<space>bx", "reset", [ActionIds.ResetBranch], "reset"),
        new("<space>bc", "branch", [ActionIds.BranchCreate], "branch"),
        new("<space>bs", "checkout", [ActionIds.BranchSwitch], "checkout"),
        new("Esc", HintVerb.Close, [ActionIds.NavigateBack]),
    ];

    private static readonly ImmutableArray<KeyHint> RebaseEditor =
    [
        ListMove,
        new("p/r/s/f/d", "action", [
            ActionIds.RebaseEditorPick,
            ActionIds.RebaseEditorReword,
            ActionIds.RebaseEditorSquash,
            ActionIds.RebaseEditorFixup,
            ActionIds.RebaseEditorDrop,
        ]),
        new("J/K", "reorder", [ActionIds.RebaseEditorMoveDown, ActionIds.RebaseEditorMoveUp]),
        new("Enter", HintVerb.Start, [ActionIds.RebaseEditorStart]),
        new("Esc", HintVerb.Cancel, [ActionIds.NavigateBack]),
    ];

    // First in the conflict editor's sets, so a narrow bar keeps the way to everything else.
    private static readonly KeyHint ConflictMenu = new("<space>.", "actions", [ActionIds.MenuOpenForRow]);

    private static readonly ImmutableArray<KeyHint> ConflictVersions =
    [
        ConflictMenu,
        new("n/N", "conflict", [ActionIds.ConflictEditorNext, ActionIds.ConflictEditorPrevious]),
        new("<space>a", "take pane", [ActionIds.ConflictEditorTake]),
        new("<space>u", "untake", [ActionIds.ConflictEditorUntake]),
        new("o/t/b", "ours/theirs/base", [
            ActionIds.ConflictEditorOurs,
            ActionIds.ConflictEditorTheirs,
            ActionIds.ConflictEditorBase,
        ]),
        new("v", "select lines", [ActionIds.VisualToggle]),
        new("e", "edit in result", [ActionIds.ConflictEditorEdit]),
        new("u", "undo", [ActionIds.ConflictEditorUndo]),
        new("Tab", "pane", [ActionIds.PaneNext]),
        new("Ctrl-s", HintVerb.Save, [ActionIds.ConflictEditorSave]),
        new("Esc", HintVerb.Close, [ActionIds.NavigateBack]),
    ];

    private static readonly ImmutableArray<KeyHint> ConflictVisual =
    [
        new("<space>a", "take lines", [ActionIds.ConflictEditorTake]),
        new("<space>u", "untake lines", [ActionIds.ConflictEditorUntake]),
        new("y", "copy lines", [ActionIds.VisualCopy]),
        ListMove,
        new("v", "end selection", [ActionIds.VisualToggle]),
    ];

    private static readonly ImmutableArray<KeyHint> ConflictResult =
    [
        ConflictMenu,
        new("n/N", "conflict", [ActionIds.ConflictEditorNext, ActionIds.ConflictEditorPrevious]),
        new("<space>u", "untake", [ActionIds.ConflictEditorUntake]),
        new("i", "type", [ActionIds.ConflictEditorEdit]),
        new("v", "select", [ActionIds.EditorSelect]),
        new("yy", "copy line", [ActionIds.ConflictEditorYankLine]),
        new("p", "paste", [ActionIds.ConflictEditorPutAfter]),
        new("u", "undo", [ActionIds.ConflictEditorUndo]),
        new("Tab", "pane", [ActionIds.PaneNext]),
        new("Ctrl-s", HintVerb.Save, [ActionIds.ConflictEditorSave]),
        new("Esc", HintVerb.Close, [ActionIds.NavigateBack]),
    ];

    private static readonly ImmutableArray<KeyHint> ConflictEdit =
    [
        .. TextTyping,
        new("Ctrl-s", HintVerb.Save, [ActionIds.ConflictEditorSave]),
    ];

    private static readonly ImmutableArray<KeyHint> RebaseMessage =
    [
        new("Ctrl-c", "copy", [ActionIds.EditorCopy]),
        new("Ctrl-x", "cut", [ActionIds.EditorCut]),
        new("Ctrl-v", "paste", [ActionIds.EditorPaste]),
        new("Ctrl-z", "undo", [ActionIds.EditorUndo]),
        new("Ctrl-g", HintVerb.Done, [ActionIds.RebaseEditorMessageSave]),
        new("Enter", HintVerb.NewLine, [ActionIds.RebaseEditorMessageNewLine]),
        new("Esc", HintVerb.Keep, [ActionIds.Cancel]),
    ];

    private static readonly ImmutableArray<KeyHint> RepeatContext =
    [
        new("+/-", "more/fewer context", [ActionIds.DiffMoreContext, ActionIds.DiffLessContext]),
        new("Esc", HintVerb.Done, [ActionIds.RepeatEnd]),
    ];

    private static readonly ImmutableArray<KeyHint> RepeatResize =
    [
        new(">/<", "wider/narrower", [ActionIds.PaneWider, ActionIds.PaneNarrower]),
        new("+/-", "taller/shorter", [ActionIds.PaneTaller, ActionIds.PaneShorter]),
        new("=", "reset", [ActionIds.PaneResetSizes]),
        new("Esc", HintVerb.Done, [ActionIds.RepeatEnd]),
    ];
}
