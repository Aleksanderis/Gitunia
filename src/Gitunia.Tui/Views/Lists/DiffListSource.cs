using System.Collections;
using System.Collections.Specialized;
using Gitunia.Core.Diff;
using Gitunia.Core.Jump.Models;
using Gitunia.Core.Lists;
using Gitunia.Core.Text;
using Gitunia.Core.Visual;
using Gitunia.Tui.Rendering.Diff;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Panes;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Views.Theme;
using Terminal.Gui.Views;

namespace Gitunia.Tui.Views.Lists;

/// <summary>List source over the rows of a <see cref="DiffDocument"/>: only the visible rows are drawn, so a 50k-line diff costs no more per frame than a small one.</summary>
public sealed class DiffListSource(GraphGlyphSet glyphs)
    : IListDataSource, IRangeSource, IJumpSource, IButtonSource, ITextSource
{
    private readonly JumpLabelCache _jump = new();
    private DiffWrapMap? _map;
    private DiffSplit? _split;
    private DiffSplitMap? _splitMap;
    private int _paneWidth;
    private DiffDocument? _groupDocument;
    private int _groupCursor = -1;
    private RowRange? _group;
    private int _gutterDigits = DiffRowRenderer.GutterDigits(0);
    private DiffDocument? _widestDocument;
    private int _widest;

    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    public DiffDocument Document { get; private set; } = DiffDocument.Empty;

    /// <summary>The change group under the cursor is marked (the Changes view diff, where a group is the unit of staging).</summary>
    public bool HighlightsGroup { get; set; }

    /// <summary>
    /// Which staging buttons the first line of the highlighted change group carries (none by default); read on every
    /// draw, as the side follows the selected file.
    /// </summary>
    public IGroupButtonSource GroupButtons { get; set; } = NoGroupButtons.Instance;

    /// <summary>Where the staging buttons' key text comes from; null uses the default keymap.</summary>
    public ChipKeys? GroupKeys { get; set; }

    /// <summary>The diff search text to highlight, null for none.</summary>
    public string? Highlight { get; set; }

    /// <summary>The text of an open quick jump, whose targets in view get labels; null when none is open.</summary>
    public string? JumpText
    {
        get => _jump.Text;
        set => _jump.Text = value;
    }

    /// <summary>The pane width in columns, set by the controller on every layout change; wrapping needs it. Zero shows the rows unwrapped.</summary>
    public int Width
    {
        get => _paneWidth;
        set
        {
            if (_paneWidth != value && (IsWrapped || IsSideBySide))
            {
                RangeInvalidated?.Invoke();
            }

            _jump.Invalidate();
            _paneWidth = value;
        }
    }

    /// <summary>Text wraps over several screen lines instead of being cut.</summary>
    public bool IsWrapped { get; private set; }

    /// <summary>
    /// Columns of the text of code lines scrolled out to the left; the line numbers and marker stay put. Always zero
    /// while the text wraps.
    /// </summary>
    public int HorizontalScroll { get; private set; }

    /// <summary>The farthest <see cref="HorizontalScroll"/>: the last column of the widest code line is still shown.</summary>
    public int MaxHorizontalScroll => IsWrapped ? 0 : Math.Max(0, WidestLine() - 1);

    /// <summary>Tabs, spaces and carriage returns are drawn as marks (text and copy are unchanged).</summary>
    public bool ShowsWhitespace { get; private set; }

    /// <summary>The side-by-side view is switched on (it shows only while the pane is wide enough and shows a diff,
    /// see <see cref="ShowsSideBySide"/>).</summary>
    public bool IsSideBySide { get; private set; }

    /// <summary>Rows are drawn as old and new side by side: switched on and the pane has the <see cref="DiffSplitRenderer.MinimumWidth"/> columns it needs.</summary>
    public bool ShowsSideBySide => IsSideBySide && !Document.IsFileContent && Width >= DiffSplitRenderer.MinimumWidth;

    /// <summary>Screen lines: one per row, or fewer or more when side by side or wrapped.</summary>
    public int Count => ShowsSideBySide ? SplitMap().Count : Map()?.Count ?? Document.Rows.Count;

    public int MaxItemLength => 0;

    public bool SuspendCollectionChangedEvent { get; set; }

    public RowRange? Range { get; set; }

    /// <summary>The characters of a character-wise selection, drawn instead of the whole rows of <see cref="Range"/>.</summary>
    public TextSelection? Text { get; set; }

    /// <summary>The selection is on the left (old) side of the side-by-side view.</summary>
    public bool IsOldSide { get; set; }

    /// <summary>There are rows to select characters in (wrapped, side by side or not).</summary>
    public bool SupportsText => Document.Rows.Count > 0;

    /// <summary>The text of the row screen line <paramref name="item"/> shows (on a side, side by side).</summary>
    /// <param name="item">The screen line.</param>
    /// <param name="isOldSide">The left side of the side-by-side view.</param>
    public string TextOf(int item, bool isOldSide)
    {
        var geometry = Geometry(Width);

        return geometry.RowOf(item, isOldSide) is { } row ? geometry.TextOf(row) : string.Empty;
    }

    /// <summary>The character under a pointer position: the pane padding and the row prefix (line numbers, marker) count as the first character.</summary>
    /// <param name="listView">The list this source is shown in.</param>
    /// <param name="column">The pointer column inside the list view.</param>
    /// <param name="row">The pointer row inside the list view.</param>
    /// <param name="isOldSide">
    /// Stay on this side of the side-by-side view; null takes the side the pointer is on.
    /// </param>
    public TextHit? HitAt(ListView listView, int column, int row, bool? isOldSide)
    {
        if (!SupportsText || Count == 0)
        {
            return null;
        }

        var padding = ScreenPadding.Columns(listView);
        var width = PanePadding.TextWidth(listView.Viewport.Width, padding);
        var item = Math.Clamp(listView.Viewport.Y + row, 0, Count - 1);

        return Geometry(width).PositionAt(item, column - padding, isOldSide);
    }

    /// <summary>The first character screen line <paramref name="item"/> shows.</summary>
    /// <param name="item">The screen line.</param>
    /// <param name="isOldSide">The left side of the side-by-side view.</param>
    public TextPosition StartAt(int item, bool isOldSide) => Geometry(Width).StartOf(item, isOldSide);

    /// <summary>The screen line that shows the character at <paramref name="position"/>.</summary>
    /// <param name="position">The position.</param>
    /// <param name="isOldSide">The left side of the side-by-side view.</param>
    public int ItemShowing(TextPosition position, bool isOldSide) => Geometry(Width).ItemShowing(position, isOldSide);

    /// <summary>
    /// The characters of a selection as they are copied: lines joined with a line feed, notes and the other side's rows
    /// left out.
    /// </summary>
    /// <param name="selection">The selection, in screen lines.</param>
    /// <param name="isOldSide">The left side of the side-by-side view.</param>
    public string CopyText(TextSelection selection, bool isOldSide)
    {
        var geometry = Geometry(Width);

        return geometry.ToRows(selection, isOldSide) is { } rows
            ? rows.TextIn(new DiffRowLines(Document, geometry, isOldSide))
            : string.Empty;
    }

    public event Action? RangeInvalidated;

    /// <summary>
    /// Shows another document and tells the list. A Visual range survives a document with the same rows (a refresh
    /// that found nothing new, #806); any other document ends it.
    /// </summary>
    public void Update(DiffDocument document)
    {
        var isSame = Range is not null && HasSameRows(Document, document);
        if (!ShowsSameFile(Document, document))
        {
            HorizontalScroll = 0;
        }

        Document = document;
        _jump.Invalidate();
        if (Range is null || !isSame)
        {
            RangeInvalidated?.Invoke();
        }

        _map = null;
        _split = null;
        _splitMap = null;
        _gutterDigits = DiffRowRenderer.GutterDigits(document.MaximumLineNumber);
        Notify();
    }

    /// <summary>Turns wrapping on or off and tells the list.</summary>
    public void SetWrapped(bool isWrapped)
    {
        IsWrapped = isWrapped;
        HorizontalScroll = 0;
        _jump.Invalidate();
        RangeInvalidated?.Invoke();
        _map = null;
        _splitMap = null;
        Notify();
    }

    /// <summary>
    /// Scrolls the code lines sideways by <paramref name="columns"/> (negative to the left), kept between the first
    /// column and <see cref="MaxHorizontalScroll"/>, and tells the list.
    /// </summary>
    /// <param name="columns">How far to scroll.</param>
    /// <returns>Whether the text moved.</returns>
    public bool ScrollSideways(int columns) => ScrollTo(HorizontalScroll + columns);

    /// <summary>Scrolls to column <paramref name="column"/> of the text, kept as for <see cref="ScrollSideways"/>.</summary>
    /// <param name="column">The first column to show.</param>
    /// <returns>Whether the text moved.</returns>
    public bool ScrollTo(int column)
    {
        var target = Math.Clamp(column, 0, MaxHorizontalScroll);
        if (target == HorizontalScroll)
        {
            return false;
        }

        HorizontalScroll = target;
        Notify();

        return true;
    }

    /// <summary>
    /// Scrolls sideways just far enough to show the character at <paramref name="position"/> (a character-wise
    /// selection's cursor), when the text is not wrapped.
    /// </summary>
    /// <param name="position">The cursor: a screen line and a character index of its row's text.</param>
    /// <param name="isOldSide">The left side of the side-by-side view.</param>
    /// <returns>Whether the text moved.</returns>
    public bool Reveal(TextPosition position, bool isOldSide)
    {
        var geometry = Geometry(Width);
        if (IsWrapped
            || geometry.RowOf(position.Line, isOldSide) is not { } row
            || !DiffRowRenderer.IsScrollable(Document.Rows[row].Kind))
        {
            return false;
        }

        var text = geometry.TextOf(row);
        var index = Math.Min(position.Column, text.Length);
        var column = ShownColumns.OfIndex(text, index, DiffRowRenderer.TabWidth);
        var columns = TextColumns(row, isOldSide);
        if (columns <= 0)
        {
            return false;
        }

        if (column < HorizontalScroll)
        {
            return ScrollTo(column);
        }

        var last = column + ShownColumns.WidthAt(text, index, DiffRowRenderer.TabWidth);

        return last > HorizontalScroll + columns && ScrollTo(last - columns);
    }

    /// <summary>Turns the whitespace marks on or off and tells the list (marks keep the layout as it is).</summary>
    public void SetWhitespace(bool showsWhitespace)
    {
        ShowsWhitespace = showsWhitespace;
        Notify();
    }

    /// <summary>Turns the side-by-side view on or off and tells the list.</summary>
    public void SetSideBySide(bool isSideBySide)
    {
        IsSideBySide = isSideBySide;
        _jump.Invalidate();
        RangeInvalidated?.Invoke();
        _splitMap = null;
        Notify();
    }

    /// <summary>The diff row shown on screen line <paramref name="line"/>.</summary>
    /// <remarks>Side by side, the first row of the line: the old side's when it has one.</remarks>
    public int RowOf(int line)
    {
        if (ShowsSideBySide)
        {
            return SplitMap().RowOf(line);
        }

        return Map() is { } current ? current.RowOf(line) : line;
    }

    /// <summary>The last diff row shown on screen line <paramref name="line"/>: the new side's row of a side-by-side line, else the same as <see cref="RowOf"/>.</summary>
    public int LastRowOf(int line) => ShowsSideBySide ? SplitMap().LastRowOf(line) : RowOf(line);

    /// <summary>The first screen line of diff row <paramref name="row"/>.</summary>
    public int LineOf(int row)
    {
        if (ShowsSideBySide)
        {
            return SplitMap().StartOf(row);
        }

        return Map() is { } current ? current.StartOf(row) : row;
    }

    /// <summary>
    /// The quick-jump targets of <paramref name="text"/> among the diff rows in view of <paramref name="listView"/>, nearest the
    /// cursor first. A row with wrapped lines is in view when any of its lines is.
    /// </summary>
    /// <param name="listView">The list this source is shown in.</param>
    /// <param name="text">The typed text.</param>
    public IReadOnlyList<JumpLabel> JumpLabels(ListView listView, string text)
    {
        var width = PanePadding.TextWidth(listView.Viewport.Width, ScreenPadding.Columns(listView));
        if (Count == 0)
        {
            return [];
        }

        var firstLine = Math.Clamp(listView.Viewport.Y, 0, Count - 1);
        var lastLine = Math.Clamp(listView.Viewport.Y + listView.Viewport.Height - 1, firstLine, Count - 1);
        var first = RowOf(firstLine);
        if (LineOf(first) < firstLine)
        {
            // A wrapped row scrolled partly off the top shows no first line, so it has no room for a label.
            first++;
        }

        var cursor = RowOf(Math.Clamp(listView.SelectedItem ?? 0, 0, Count - 1));
        if (ShowsSideBySide)
        {
            return SplitJumpLabels(text, firstLine, lastLine, cursor, width);
        }

        var window = new JumpWindow(first, LastRowOf(lastLine) - first + 1, cursor);

        return _jump.Labels(text, window, width, () => new DiffJumpRows(Document, width, _gutterDigits, glyphs.Ellipsis));
    }

    public bool IsMarked(int item) => false;

    public void SetMark(int item, bool value)
    {
    }

    public IList ToList() => Array.Empty<object>();

    public void Render(ListView listView, bool selected, int item, int col, int row, int width, int viewportX = 0)
    {
        var columns = ScreenPadding.Columns(listView);
        var current = Map();
        width = PanePadding.TextWidth(width, columns);
        var isRange = Range?.Contains(item) == true && Text is null;
        var isRangeCursor = isRange && selected;
        selected |= isRange;
        var jump = ShowsSideBySide ? null : JumpLabelAt(listView, current, item);
        var line = LineAt(listView, current, item, width, selected, jump);
        line = MarkText(line, item, width);
        var padded = PanePadding.Wrap(line, columns);
        if (IsInCursorGroup(listView, item))
        {
            if (GroupButtonsAt(listView, item, columns, width) is { Count: > 0 } buttons)
            {
                padded = ChangeGroupButtons.Overlay(padded, buttons, columns, glyphs);
            }

            padded = ChangeGroupMarker.Mark(padded, glyphs);
        }

        LinePainter.Paint(listView, padded, col, row, listView.HasFocus, isRange, isRangeCursor);
    }

    public void Dispose()
    {
    }

    // The layout of the text for the current wrap and side-by-side state, in a text area of the given width.
    private DiffTextGeometry Geometry(int width) => new(
        Document,
        ShowsSideBySide ? null : Map(),
        ShowsSideBySide ? SplitMap() : null,
        width,
        _gutterDigits,
        HorizontalScroll);

    // Columns the text of a row has room for on its side.
    private int TextColumns(int row, bool isOldSide)
    {
        if (!ShowsSideBySide)
        {
            return Width - DiffRowRenderer.PrefixWidth(Document.Rows[row], _gutterDigits);
        }

        var side = isOldSide ? DiffSplitRenderer.LeftWidth(Width) : DiffSplitRenderer.RightWidth(Width);

        return side - DiffSplitRenderer.SidePrefixWidth(_gutterDigits);
    }

    // The columns of the widest code line of the document, measured once per document.
    private int WidestLine()
    {
        if (!ReferenceEquals(_widestDocument, Document))
        {
            _widestDocument = Document;
            _widest = 0;
            foreach (var row in Document.Rows)
            {
                if (DiffRowRenderer.IsScrollable(row.Kind))
                {
                    _widest = Math.Max(_widest, TextWidth.Of(DiffRowRenderer.ExpandTabs(row.Text)));
                }
            }
        }

        return _widest;
    }

    // The same file or content again (a refresh, another set of context lines), so the place in its lines is kept.
    private static bool ShowsSameFile(DiffDocument previous, DiffDocument next) =>
        previous.ContentPath == next.ContentPath
        && (previous.FilePaths.Count > 0) == (next.FilePaths.Count > 0)
        && (previous.FilePaths.Count == 0 || previous.FilePaths[0].SequenceEqual(next.FilePaths[0]));

    // The line with the selected characters of a character-wise selection in the selection tint.
    private StyledLine MarkText(StyledLine line, int item, int width)
    {
        if (Text is not { } selection || item < 0 || item >= Count)
        {
            return line;
        }

        var geometry = Geometry(width);
        if (geometry.ToRows(selection, IsOldSide) is not { } rows
            || geometry.RowOf(item, IsOldSide) is not { } row
            || rows.SpanOn(row, geometry.TextOf(row)) is not { } span
            || geometry.ColumnsOf(item, IsOldSide, span) is not { } columns)
        {
            return line;
        }

        return SelectionMarker.Mark(line, columns.From, columns.To);
    }

    /// <summary>
    /// The view of the group button under the pointer at <paramref name="column"/>, <paramref name="row"/> (inside
    /// <paramref name="listView"/>), or null when there is none there: the buttons sit on the first line of the change
    /// group under the cursor only.
    /// </summary>
    public string? ButtonAt(ListView listView, int column, int row)
    {
        var item = listView.Viewport.Y + row;
        var columns = ScreenPadding.Columns(listView);
        var width = PanePadding.TextWidth(listView.Viewport.Width, columns);

        if (IsInCursorGroup(listView, item) && GroupButtonsAt(listView, item, columns, width) is { } buttons)
        {
            return TitleButton.ViewAt(buttons, column);
        }

        return null;
    }

    /// <summary>
    /// Whether screen line <paramref name="item"/> is in the change group under the cursor; never while a Visual range is open
    /// (the range is then what the keys act on) or when <see cref="HighlightsGroup"/> is off.
    /// </summary>
    public bool IsInCursorGroup(ListView listView, int item)
    {
        if (!HighlightsGroup || Range is not null || Count == 0 || item < 0 || item >= Count)
        {
            return false;
        }

        var cursor = RowOf(Math.Clamp(listView.SelectedItem ?? 0, 0, Count - 1));
        if (!ReferenceEquals(_groupDocument, Document) || _groupCursor != cursor)
        {
            _groupDocument = Document;
            _groupCursor = cursor;
            _group = DiffSelection.GroupRowsAt(Document, cursor);
        }

        return _group is { } group && RowOf(item) <= group.Last && LastRowOf(item) >= group.First;
    }

    // The buttons for screen line item, which must be in the cursor's group: only its first line has them.
    // They only go where the line's text ends before them; a longer line keeps all its text (#808).
    private IReadOnlyList<TitleButton>? GroupButtonsAt(ListView listView, int item, int columns, int width)
    {
        if (_group is not { } group || item != LineOf(group.First))
        {
            return null;
        }

        var line = LineAt(listView, Map(), item, width, false, null);

        return ChangeGroupButtons.Layout(
            width,
            columns,
            GroupButtons.Buttons(),
            GroupKeys,
            ChangeGroupButtons.ContentWidth(line));
    }

    // The rows, hunk and file markers and file paths are equal: every row index means what it meant before.
    private static bool HasSameRows(DiffDocument previous, DiffDocument next) =>
        previous.ContentPath == next.ContentPath
        && previous.Rows.SequenceEqual(next.Rows)
        && previous.HunkRows.SequenceEqual(next.HunkRows)
        && previous.FileRows.SequenceEqual(next.FileRows)
        && previous.FilePaths.Count == next.FilePaths.Count
        && previous.FilePaths.Zip(next.FilePaths).All(pair => pair.First.SequenceEqual(pair.Second));

    private DiffWrapMap? Map()
    {
        var width = IsWrapped ? Width : 0;
        if (width <= 0)
        {
            return null;
        }

        if (_map is null || !ReferenceEquals(_map.Document, Document))
        {
            _map = DiffWrapMap.Build(Document, width);
        }
        else if (_map.Width != width)
        {
            _map = _map.Resize(width);
        }

        return _map;
    }

    private DiffSplitMap SplitMap()
    {
        _split ??= DiffSplitLayout.Build(Document);
        if (_splitMap is null || _splitMap.IsWrapped != IsWrapped)
        {
            _splitMap = DiffSplitMap.Build(Document, _split, Width, IsWrapped);
        }
        else if (_splitMap.Width != Width)
        {
            _splitMap = _splitMap.Resize(Width);
        }

        return _splitMap;
    }

    private StyledLine LineAt(
        ListView listView,
        DiffWrapMap? current,
        int item,
        int width,
        bool selected,
        JumpLabel? jump)
    {
        if (ShowsSideBySide)
        {
            return SplitLine(listView, item, width, selected);
        }

        if (current is not null && item >= 0 && item < current.Count)
        {
            return WrappedLine(current, item, width, selected, jump);
        }

        if (current is null && item >= 0 && item < Document.Rows.Count)
        {
            return DiffRowRenderer.Render(
                Document.Rows[item],
                width,
                _gutterDigits,
                Highlight,
                selected,
                glyphs,
                jump,
                ShowsWhitespace,
                DiffWordHighlights.ChangesOf(Document, item),
                HorizontalScroll);
        }

        return new LineBuilder(width, glyphs.Ellipsis).Build();
    }

    private StyledLine SplitLine(ListView listView, int item, int width, bool isSelected)
    {
        var current = SplitMap();
        if (item < 0 || item >= current.Count)
        {
            return new LineBuilder(width, glyphs.Ellipsis).Build();
        }

        var index = current.SplitLineOf(item);
        var segment = item - current.StartOfSplitLine(index);
        var splitLine = current.Split.Lines[index];
        JumpLabel? left = null;
        JumpLabel? right = null;
        if (segment == 0 && !string.IsNullOrEmpty(JumpText))
        {
            JumpLabels(listView, JumpText);
            left = _jump.LabelOf(splitLine.LeftRow);
            var sharesRow = splitLine.IsFull || splitLine.LeftRow == splitLine.RightRow;
            right = sharesRow ? null : _jump.LabelOf(splitLine.RightRow);
        }

        return DiffSplitRenderer.Render(
            Document,
            current.Split.Lines[index],
            segment,
            width,
            _gutterDigits,
            Highlight,
            isSelected,
            IsWrapped,
            glyphs,
            left,
            right,
            ShowsWhitespace,
            HorizontalScroll);
    }

    private StyledLine WrappedLine(DiffWrapMap current, int item, int width, bool isSelected, JumpLabel? jump)
    {
        var row = current.RowOf(item);
        return DiffRowRenderer.RenderSegment(
            Document.Rows[row],
            item - current.StartOf(row),
            width,
            _gutterDigits,
            Highlight,
            isSelected,
            glyphs,
            jump,
            ShowsWhitespace,
            DiffWordHighlights.ChangesOf(Document, row));
    }

    // The labels are worked out once per frame (the first line asks); only the first line of a wrapped row shows its label.
    private JumpLabel? JumpLabelAt(ListView listView, DiffWrapMap? current, int item)
    {
        if (string.IsNullOrEmpty(JumpText) || item < 0 || item >= Count)
        {
            return null;
        }

        var row = current is null ? item : current.RowOf(item);
        if (current is not null && current.StartOf(row) != item)
        {
            return null;
        }

        JumpLabels(listView, JumpText);

        return _jump.LabelOf(row);
    }

    // Side by side the rows of a line sit in two halves: the window spans the rows of the lines in view, and rows between
    // that are on lines out of view get no text (DiffJumpRows), so no label is hidden off screen.
    private IReadOnlyList<JumpLabel> SplitJumpLabels(string text, int firstLine, int lastLine, int cursor, int width)
    {
        var map = SplitMap();
        var first = map.SplitLineOf(firstLine);
        if (map.StartOfSplitLine(first) < firstLine)
        {
            first++;
        }

        var last = map.SplitLineOf(lastLine);
        if (first > last)
        {
            return [];
        }

        var low = int.MaxValue;
        var high = -1;
        for (var index = first; index <= last; index++)
        {
            var line = map.Split.Lines[index];
            low = Math.Min(low, line.FirstRow);
            high = Math.Max(high, line.LastRow);
        }

        var window = new JumpWindow(low, high - low + 1, cursor);
        var stamp = HashCode.Combine(width, first, last, IsWrapped);
        return _jump.Labels(
            text,
            window,
            stamp,
            () => new DiffJumpRows(Document, width, _gutterDigits, glyphs.Ellipsis, map.Split, first, last));
    }

    private void Notify()
    {
        if (!SuspendCollectionChangedEvent)
        {
            CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));
        }
    }
}
