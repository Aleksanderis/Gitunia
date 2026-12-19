using Gitunia.Core.Diff;
using Gitunia.Core.Lists;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.History.Models;

namespace Gitunia.Core.FileHistory;

/// <summary>
/// The open file history: whose file, its commits (newest first), the highlighted one and the diff of the file in
/// that commit. Pure. The lists are bounded (<see cref="FileHistoryReducer.EntryLimit"/> commits, one file's diff), so
/// like the reflog they stay in the state.
/// </summary>
/// <param name="TabId">The tab the history was opened in; the jump to the graph acts on that tab.</param>
/// <param name="Path">The path the file has at <paramref name="Revision"/>.</param>
/// <param name="Revision">Where the history starts (a commit hash, or <c>HEAD</c>).</param>
/// <param name="Entries">Every commit read.</param>
/// <param name="SelectedIndex">Index into <paramref name="Entries"/>.</param>
/// <param name="Diff">The diff of the highlighted commit, null while it is read or when there is no commit.</param>
/// <param name="DiffFailure">Why the diff could not be read, empty when it could.</param>
/// <param name="DiffScroll">How far the right side is scrolled: the lines of the commit details that did not fit,
/// then the diff rows.</param>
/// <param name="DiffColumn">The first diff text column shown (sideways scroll); 0 shows the lines from their start.</param>
/// <param name="Range">The lines the history follows, null for the whole file.</param>
public sealed record FileHistoryState(
    TabId TabId,
    string Path,
    string Revision,
    IReadOnlyList<FileHistoryEntry> Entries,
    int SelectedIndex = 0,
    DiffDocument? Diff = null,
    string DiffFailure = "",
    int DiffScroll = 0,
    LineRange? Range = null,
    int DiffColumn = 0)
{
    /// <summary>The highlighted commit, null when the history is empty.</summary>
    public FileHistoryEntry? Selected =>
        Entries.Count == 0 ? null : Entries[ListViewport.ClampIndex(SelectedIndex, Entries.Count)];

    /// <summary>Moves the highlight to <paramref name="index"/>, clamped to the entries; the diff is dropped.</summary>
    public FileHistoryState MoveTo(int index) =>
        this with
        {
            SelectedIndex = ListViewport.ClampIndex(index, Entries.Count),
            Diff = null,
            DiffFailure = string.Empty,
            DiffScroll = 0,
            DiffColumn = 0,
        };

    /// <summary>The diff text scrolled sideways by <paramref name="columns"/>, kept between the first column and the
    /// last column of the widest line (<paramref name="widest"/> columns).</summary>
    /// <param name="columns">The columns to move; negative scrolls left.</param>
    /// <param name="widest">The columns of the widest diff line.</param>
    public FileHistoryState ScrollSideways(int columns, int widest) =>
        this with { DiffColumn = Math.Clamp(DiffColumn + columns, 0, Math.Max(0, widest - 1)) };

    /// <summary>The right side scrolled by <paramref name="rows"/>: first through the part of the commit details
    /// that does not fit (<paramref name="detailsOverflow"/> lines), then through the diff, kept inside it.</summary>
    /// <param name="rows">The rows to move; negative scrolls up.</param>
    /// <param name="detailsOverflow">The lines of the commit details below what is shown of them.</param>
    public FileHistoryState ScrollBy(int rows, int detailsOverflow = 0)
    {
        var last = Math.Max(0, (Diff?.Rows.Count ?? 0) - 1) + detailsOverflow;

        return this with { DiffScroll = Math.Clamp(DiffScroll + rows, 0, last) };
    }
}
