using System.Collections.Immutable;
using Gitunia.Core.Config.Models;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Keymap.Repeat;
using Gitunia.Core.Text;
using Gitunia.Core.Workspaces.Panes;

namespace Gitunia.Core.Hints;

/// <summary>
/// The key hints the status bar shows for the focused pane and for the repository picker. Help, commands and back
/// come first so a narrow terminal cuts the pane's own hints, not those. A pane lists only a few essential keys; the
/// rest is in the help (#1588).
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

    // A hint without actions names a chord group (the which-key popup lists its continuations): the test checks the
    // keymap binds something below the prefix instead of one action per key.
    // The leader key: the which-key popup lists what follows it (#1588). A chord group, so no action.
    private static readonly KeyHint WhichKeyMenu = new("<space>", "menu", []);

    private static readonly KeyHint ViewOptions = new("<space>v", "view options", []);

    private static readonly ImmutableArray<KeyHint> Graph =
    [
        .. Pinned,
        new("j/k", HintVerb.Move, [ActionIds.ListDown, ActionIds.ListUp]),
        WhichKeyMenu,
        new("<space>s", "Changes view", [ActionIds.WorkingTreeToggle]),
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
        new("j/k", HintVerb.Move, [ActionIds.ListDown, ActionIds.ListUp]),
        new("l/Enter", "expand", [ActionIds.SidebarExpand, ActionIds.SidebarActivate]),
        new("/", "filter", [ActionIds.SidebarFilter]),
    ];

    private static readonly ImmutableArray<KeyHint> Detail =
    [
        .. Pinned,
        new("j/k", HintVerb.Move, [ActionIds.ListDown, ActionIds.ListUp]),
        new("Enter", HintVerb.Open, [ActionIds.DetailOpenDiff]),
        new("]/[", "tabs", [ActionIds.DetailNextTab, ActionIds.DetailPreviousTab]),
        new("Esc", HintVerb.Back, [ActionIds.NavigateBack]),
    ];

    private static readonly ImmutableArray<KeyHint> DetailChanges =
    [
        .. Detail,
        ViewOptions,
    ];

    private static readonly ImmutableArray<KeyHint> Diff =
    [
        .. Pinned,
        new("j/k", HintVerb.Move, [ActionIds.ListDown, ActionIds.ListUp]),
        new("]c/[c", "hunk", [ActionIds.DiffNextHunk, ActionIds.DiffPreviousHunk]),
        new("/", "search", [ActionIds.DiffSearchOpen]),
        ViewOptions,
        new("Esc", HintVerb.Back, [ActionIds.NavigateBack]),
    ];

    private static readonly ImmutableArray<KeyHint> FileContent =
    [
        .. Pinned,
        new("j/k", HintVerb.Move, [ActionIds.ListDown, ActionIds.ListUp]),
        new("/", "search", [ActionIds.DiffSearchOpen]),
        new("Esc", HintVerb.Back, [ActionIds.NavigateBack]),
    ];

    private static readonly ImmutableArray<KeyHint> WorkingDiffCommon =
    [
        new("]c/[c", "change", [ActionIds.DiffNextHunk, ActionIds.DiffPreviousHunk]),
        new("Esc", HintVerb.Back, [ActionIds.NavigateBack]),
    ];

    private static readonly ImmutableArray<KeyHint> WorkingUnstagedDiff =
    [
        .. Pinned,
        new("j/k", HintVerb.Move, [ActionIds.ListDown, ActionIds.ListUp]),
        new("<space>a", "stage change", [ActionIds.WorkingTreeStage]),
        new("v", "select lines", [ActionIds.VisualToggle]),
        .. WorkingDiffCommon,
    ];

    private static readonly ImmutableArray<KeyHint> WorkingStagedDiff =
    [
        .. Pinned,
        new("j/k", HintVerb.Move, [ActionIds.ListDown, ActionIds.ListUp]),
        new("<space>u", "unstage change", [ActionIds.WorkingTreeUnstage]),
        new("v", "select lines", [ActionIds.VisualToggle]),
        .. WorkingDiffCommon,
    ];

    private static readonly ImmutableArray<KeyHint> WorkingUnstaged =
    [
        .. Pinned,
        new("j/k", HintVerb.Move, [ActionIds.ListDown, ActionIds.ListUp]),
        new("<space>a", "stage", [ActionIds.WorkingTreeStage]),
        new("Enter", HintVerb.Open, [ActionIds.WorkingTreeOpenDiff]),
        new("<space>d", "discard", [ActionIds.WorkingTreeDiscard]),
        new("<space>c", "message", [ActionIds.WorkingTreeWriteMessage]),
    ];

    // The cursor is on a conflicted file: the editor is the first pane hint, so a narrow bar cuts the others (#742).
    private static readonly ImmutableArray<KeyHint> WorkingUnstagedConflict =
    [
        .. Pinned,
        new("Enter", ConflictEditorLabel, [ActionIds.WorkingTreeOpenDiff]),
        .. WorkingUnstaged.Skip(Pinned.Length).Where(hint => hint.Description != "diff"),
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
        new("j/k", HintVerb.Move, [ActionIds.ListDown, ActionIds.ListUp]),
        new("<space>u", "unstage", [ActionIds.WorkingTreeUnstage]),
        new("Enter", HintVerb.Open, [ActionIds.WorkingTreeOpenDiff]),
        new("<space>c", "message", [ActionIds.WorkingTreeWriteMessage]),
    ];

    private static readonly ImmutableArray<KeyHint> WorkingMessage =
    [
        .. Pinned,
        new("i", "write", [ActionIds.WorkingTreeEditMessage]),
        new("<space>c", "commit", [ActionIds.WorkingTreeCommit]),
        new("<space>ec", "$EDITOR", [ActionIds.ToolCommitEditor]),
    ];

    private static readonly ImmutableArray<KeyHint> MessageEditing =
    [
        new("Esc", HintVerb.Keep, [ActionIds.Cancel]),
        new("Ctrl-g", HintVerb.Commit, [ActionIds.WorkingTreeCommit]),
        new("Alt-s/Alt-n/Alt-a", "options", [ActionIds.WorkingTreeToggleSignOff, ActionIds.WorkingTreeToggleNoVerify, ActionIds.WorkingTreeToggleAmend]),
    ];

    private static readonly ImmutableArray<KeyHint> Palette =
    [
        new("Ctrl-j/k", HintVerb.Move, [ActionIds.PaletteNext, ActionIds.PalettePrevious]),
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
        new("j/k", HintVerb.Move, [ActionIds.ListDown, ActionIds.ListUp]),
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

    private static readonly ImmutableArray<KeyHint> ConflictVersions =
    [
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
        new("j/k", HintVerb.Move, [ActionIds.ListDown, ActionIds.ListUp]),
        new("v", "end selection", [ActionIds.VisualToggle]),
    ];

    private static readonly ImmutableArray<KeyHint> ConflictResult =
    [
        new("n/N", "conflict", [ActionIds.ConflictEditorNext, ActionIds.ConflictEditorPrevious]),
        new("<space>u", "untake", [ActionIds.ConflictEditorUntake]),
        new("i", "type", [ActionIds.ConflictEditorEdit]),
        new("yy/p", "copy/put line", [ActionIds.ConflictEditorYankLine, ActionIds.ConflictEditorPutAfter]),
        new("u", "undo", [ActionIds.ConflictEditorUndo]),
        new("Tab", "pane", [ActionIds.PaneNext]),
        new("Ctrl-s", HintVerb.Save, [ActionIds.ConflictEditorSave]),
        new("Esc", HintVerb.Close, [ActionIds.NavigateBack]),
    ];

    private static readonly ImmutableArray<KeyHint> ConflictEdit =
    [
        new("Esc", HintVerb.Keep, [ActionIds.Cancel]),
        new("Ctrl-g", HintVerb.Done, [ActionIds.ConflictEditorEditDone]),
        new("Enter", HintVerb.NewLine, [ActionIds.ConflictEditorEditNewLine]),
    ];

    private static readonly ImmutableArray<KeyHint> RebaseMessage =
    [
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

    /// <summary>The only hint line of a pane while its repeat mode is on (#758).</summary>
    /// <param name="kind">What the mode repeats.</param>
    public static IReadOnlyList<KeyHint> ForRepeat(RepeatKind kind) =>
        kind == RepeatKind.Context ? RepeatContext : RepeatResize;

    /// <summary>The hints of the focused <paramref name="pane"/>; file content has its own.</summary>
    /// <param name="pane">The focused pane.</param>
    /// <param name="showsFileContent">Whether the diff pane shows file content.</param>
    /// <param name="onConflict">Whether the working-tree selection is a conflicted file: the Unstaged list and its
    /// diff then lead with the conflict editor's keys (#742).</param>
    /// <param name="onRefusedConflict">Whether the selection is a conflicted file the editor does not take
    /// (delete/modify and the like): the same two panes then lead with the mergetool key instead.</param>
    public static IReadOnlyList<KeyHint> For(
        PaneKind pane,
        bool showsFileContent,
        bool onConflict = false,
        bool onRefusedConflict = false)
    {
        if (onRefusedConflict && pane == PaneKind.WorkingUnstaged)
        {
            return WorkingUnstagedRefused;
        }

        if (onRefusedConflict && pane == PaneKind.WorkingUnstagedDiff)
        {
            return WorkingUnstagedDiffRefused;
        }

        if (onConflict && pane == PaneKind.WorkingUnstaged)
        {
            return WorkingUnstagedConflict;
        }

        if (onConflict && pane == PaneKind.WorkingUnstagedDiff)
        {
            return WorkingUnstagedDiffConflict;
        }

        return pane == PaneKind.Diff && showsFileContent ? FileContent : For(pane);
    }

    /// <summary>
    /// <paramref name="hints"/> with <c>&lt;space&gt;gr conflict editor</c> right after help, commands and quit: the
    /// working tree has conflicted files (a stopped operation or a stash pop),
    /// and the key works from every pane (#742). Hints
    /// that already lead with the editor are returned as they are.
    /// </summary>
    /// <param name="hints">The hints of the focused pane.</param>
    public static IReadOnlyList<KeyHint> WithConflictEditor(IReadOnlyList<KeyHint> hints) =>
        WithConflictHint(hints, ConflictEditorHint, ConflictEditorLabel);

    /// <summary>
    /// <paramref name="hints"/> with <c>&lt;space&gt;em mergetool</c> in the same place, for conflicted files
    /// that are all ones the editor does not take (#742).
    /// </summary>
    /// <param name="hints">The hints of the focused pane.</param>
    public static IReadOnlyList<KeyHint> WithConflictMergetool(IReadOnlyList<KeyHint> hints) =>
        WithConflictHint(hints, ConflictMergetoolHint, MergetoolLabel);

    private static IReadOnlyList<KeyHint> WithConflictHint(IReadOnlyList<KeyHint> hints, KeyHint lead, string label)
    {
        if (hints.Any(hint => hint.Description == label))
        {
            return hints;
        }

        return [.. hints.Take(Pinned.Length), lead, .. hints.Skip(Pinned.Length)];
    }

    /// <summary>
    /// <paramref name="hints"/> as the <c>hints.statusBar</c> option wants them (#837): all of them, only help,
    /// commands and quit, or none. The keys keep working whatever is shown.
    /// </summary>
    /// <param name="hints">The hints of the focused pane.</param>
    /// <param name="mode">The option.</param>
    /// <param name="level">
    /// The command level (#839): a hint whose actions are all above it is left out (the keys keep working). Defaults
    /// to every command.
    /// </param>
    public static IReadOnlyList<KeyHint> Limit(
        IReadOnlyList<KeyHint> hints,
        StatusBarHintMode mode,
        CommandLevel level = CommandLevel.AdvancedPlus) => mode switch
        {
            StatusBarHintMode.Minimal => Pinned,
            StatusBarHintMode.Off => [],
            _ => Listed(hints, level),
        };

    /// <summary>
    /// True when the hint names a chord group (no actions) or at least one of its actions is listed at <paramref
    /// name="level"/>.
    /// </summary>
    /// <param name="hint">The hint.</param>
    /// <param name="level">The command level.</param>
    public static bool IsListedAt(KeyHint hint, CommandLevel level) =>
        hint.Actions.IsDefaultOrEmpty || hint.Actions.Any(action => ActionCatalog.IsListedAt(action, level));

    private static IReadOnlyList<KeyHint> Listed(IReadOnlyList<KeyHint> hints, CommandLevel level) =>
        hints.All(hint => IsListedAt(hint, level)) ? hints : [.. hints.Where(hint => IsListedAt(hint, level))];
}
