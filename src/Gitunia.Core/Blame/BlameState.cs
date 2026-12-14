using System.Collections.Immutable;
using Gitunia.Core.Editing;
using Gitunia.Core.Text;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Blame.Models;

namespace Gitunia.Core.Blame;

/// <summary>
/// The open blame view: which file, how far the read is and the cursor. The lines and their commits are not here (they
/// grow with the file): they live in the blame store of <c>Gitunia.App</c>, which the view reads by index. Pure.
/// </summary>
/// <param name="TabId">The tab the view was opened in; showing a commit runs in that tab.</param>
/// <param name="Path">The file, relative to the repository root.</param>
/// <param name="Title">What the title shows: the path and where it is read from.</param>
/// <param name="LineCount">The lines of the file; 0 until the file is read.</param>
/// <param name="BlamedLines">How many lines already know their commit.</param>
/// <param name="IsComplete">True once git finished the blame.</param>
/// <param name="Cursor">The highlighted line (zero-based).</param>
/// <param name="Search">The search text and its caret; empty text when no search is active.</param>
/// <param name="IsEditingSearch">True while the search box takes typed text.</param>
/// <param name="Revision">The revision blamed, null for the working tree file; <c>&lt;id&gt;^</c> after a re-blame at a
/// parent.</param>
/// <param name="Options">The -w, -M and -C switches, null for none.</param>
/// <param name="IgnoreRevsFile">The value of <c>blame.ignoreRevsFile</c> when git uses one, else null.</param>
/// <param name="Back">The earlier blames; the last one is where Esc goes back to.</param>
/// <param name="Selection">The selected lines or characters, null when none; the cursor is its moving end.</param>
/// <param name="HorizontalScroll">The first code column shown (sideways scroll); 0 shows the lines from their start.</param>
/// <param name="PinnedTop">The first shown line while the mouse drives the view, so the lines do not scroll under the
/// pointer; null lets the view centre the cursor (any key or search clears it).</param>
public sealed record BlameState(
    TabId TabId,
    string Path,
    string Title,
    int LineCount = 0,
    int BlamedLines = 0,
    bool IsComplete = false,
    int Cursor = 0,
    TextField? Search = null,
    bool IsEditingSearch = false,
    string? Revision = null,
    BlameOptions? Options = null,
    string? IgnoreRevsFile = null,
    ImmutableArray<BlameStep> Back = default,
    BlameSelection? Selection = null,
    int? PinnedTop = null,
    int HorizontalScroll = 0)
{
    /// <summary>The width of a tab stop in the code column.</summary>
    public const int TabWidth = 4;

    /// <summary>The search text and its caret.</summary>
    public TextField Search { get; init; } = Search ?? new TextField();

    /// <summary>The search text, empty when no search is active.</summary>
    public string SearchText => Search.Text;

    /// <summary>The switches in force (none when not set).</summary>
    public BlameOptions ActiveOptions => Options ?? BlameOptions.None;

    /// <summary>The earlier blames, empty when the view shows the first.</summary>
    public ImmutableArray<BlameStep> Steps => Back.IsDefault ? [] : Back;

    /// <summary>True when a search is active (being typed or accepted).</summary>
    public bool HasSearch => SearchText.Length > 0 || IsEditingSearch;

    /// <summary>Moves the cursor to <paramref name="index"/>, clamped to the lines.</summary>
    public BlameState MoveTo(int index) =>
        this with { Cursor = LineCount == 0 ? 0 : Math.Clamp(index, 0, LineCount - 1) };

    /// <summary>The code scrolled sideways by <paramref name="columns"/>, kept between the first column and the last
    /// column of the widest line (<paramref name="widest"/> columns).</summary>
    /// <param name="columns">The columns to move; negative scrolls left.</param>
    /// <param name="widest">The columns of the widest line.</param>
    public BlameState ScrollSideways(int columns, int widest) =>
        this with { HorizontalScroll = Math.Clamp(HorizontalScroll + columns, 0, Math.Max(0, widest - 1)) };

    /// <summary>The code scrolled the least that shows the character at <paramref name="index"/> of
    /// <paramref name="text"/>, when it is outside the <paramref name="viewColumns"/> shown columns.</summary>
    /// <param name="text">The text of the line.</param>
    /// <param name="index">The index of the caret character.</param>
    /// <param name="viewColumns">The columns of code the view shows; 0 when unknown (nothing moves).</param>
    public BlameState KeepCaretInView(string text, int index, int viewColumns)
    {
        if (viewColumns <= 0)
        {
            return this;
        }

        var clamped = Math.Min(index, text.Length);
        var column = ShownColumns.OfIndex(text, clamped, TabWidth);
        var last = column + ShownColumns.WidthAt(text, clamped, TabWidth);
        if (column < HorizontalScroll)
        {
            return this with { HorizontalScroll = column };
        }

        return last > HorizontalScroll + viewColumns ? this with { HorizontalScroll = last - viewColumns } : this;
    }

    /// <summary>Starts a fresh search in the box.</summary>
    public BlameState OpenSearch() => this with { Search = new TextField(), IsEditingSearch = true };

    /// <summary>Leaves the box and keeps the search active (so <c>n</c> and <c>N</c> work).</summary>
    public BlameState AcceptSearch() => this with { IsEditingSearch = false };

    /// <summary>Drops the search.</summary>
    public BlameState ClearSearch() => this with { Search = new TextField(), IsEditingSearch = false };
}
