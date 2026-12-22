using Gitunia.Core.Text;
using Gitunia.Core.Config.Models;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Keymap.Repeat;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Git.History.Models;

namespace Gitunia.Core.Hints;

// The fixed hint sets of the panes, overlays and editors, and which of them a pane shows.
public static partial class HintSet
{
    /// <summary>The hints of the detail pane while its Changes tab is selected.</summary>
    public static IReadOnlyList<KeyHint> ForDetailChanges() => DetailChanges;

    /// <summary>The hints of the graph while a commit is marked for a comparison (#636).</summary>
    public static IReadOnlyList<KeyHint> ForGraphComparing() => GraphComparing;

    public static IReadOnlyList<KeyHint> For(PaneKind pane) => pane switch
    {
        PaneKind.Sidebar => Sidebar,
        PaneKind.Detail => Detail,
        PaneKind.Diff => Diff,
        PaneKind.WorkingUnstaged => WorkingUnstaged,
        PaneKind.WorkingStaged => WorkingStaged,
        PaneKind.WorkingUnstagedDiff => WorkingUnstagedDiff,
        PaneKind.WorkingStagedDiff => WorkingStagedDiff,
        PaneKind.WorkingMessage => WorkingMessage,
        _ => Graph,
    };

    /// <summary>
    /// The hints while the commit message box is in Insert mode (typed keys are text, so only these act).
    /// </summary>
    public static IReadOnlyList<KeyHint> ForMessageEditing() => MessageEditing;

    /// <summary>The hints while a text editor has a Normal mode selection.</summary>
    public static IReadOnlyList<KeyHint> ForTextSelection() => TextSelecting;

    /// <summary>The hints while the file history is open.</summary>
    public static IReadOnlyList<KeyHint> ForFileHistory() => FileHistory;

    /// <summary>
    /// The hints while the history of a line range is open: the file history set led by a hint naming the range, so
    /// the view is not mistaken for the whole-file history.
    /// </summary>
    /// <param name="range">The lines the history follows.</param>
    public static IReadOnlyList<KeyHint> ForLineHistory(LineRange range) =>
        [new KeyHint($"Lines {range.Label}", "history", []), .. FileHistory];

    /// <summary>The hints while the rebase todo editor is open.</summary>
    public static IReadOnlyList<KeyHint> ForRebaseEditor() => RebaseEditor;

    /// <summary>The keys of the rebase todo editor that none of its chips names: the footer of its list.</summary>
    public static IReadOnlyList<KeyHint> ForRebaseList() => RebaseList;

    /// <summary>The hints while the conflict editor's cursor is in a version pane (base, ours or theirs).</summary>
    public static IReadOnlyList<KeyHint> ForConflictVersions() => ConflictVersions;

    /// <summary>The hints while lines are selected in a version pane of the conflict editor.</summary>
    public static IReadOnlyList<KeyHint> ForConflictVisual() => ConflictVisual;

    /// <summary>The hints while the conflict editor's cursor is in the result pane (Normal mode).</summary>
    public static IReadOnlyList<KeyHint> ForConflictResult() => ConflictResult;

    /// <summary>The hints while the conflict editor's result is typed in (Insert mode).</summary>
    public static IReadOnlyList<KeyHint> ForConflictEdit() => ConflictEdit;

    /// <summary>The hints while a reword's message is edited in the rebase todo editor.</summary>
    public static IReadOnlyList<KeyHint> ForRebaseMessage() => RebaseMessage;

    /// <summary>The hints in the footer of the commands popup.</summary>
    public static IReadOnlyList<KeyHint> ForPalette() => Palette;

    /// <summary>Whether the hint is one of those the status bar always shows: help, commands and quit.</summary>
    /// <param name="hint">The hint.</param>
    public static bool IsPinned(KeyHint hint) => Pinned.Contains(hint);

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
        WithConflictHint(hints, ConflictEditorHint, HintVerb.Resolve);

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
