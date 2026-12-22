namespace Gitunia.Core.Editing;

public sealed partial class MessageEditor
{
    private TextPosition? _anchor;

    /// <summary>Which Normal mode selection is open; <see cref="TextVisual.None"/> while typing.</summary>
    public TextVisual Visual { get; private set; }

    /// <summary>
    /// The selected text; null when nothing is selected. While typing it runs from the anchor to the caret between
    /// characters; a Normal mode selection includes the character under the block cursor, or whole lines.
    /// </summary>
    public TextSelection? Selection
    {
        get
        {
            if (_anchor is not { } anchor)
            {
                return null;
            }

            var cursor = new TextPosition(CursorRow, CursorColumn);
            var isForward = !IsBefore(cursor, anchor);
            var start = isForward ? anchor : cursor;
            var end = isForward ? cursor : anchor;
            if (Visual == TextVisual.Characters)
            {
                end = After(end);
            }
            else if (Visual == TextVisual.Lines)
            {
                start = new TextPosition(start.Row, 0);
                end = end.Row < _lines.Count - 1
                    ? new TextPosition(end.Row + 1, 0)
                    : new TextPosition(end.Row, _lines[end.Row].Length);
            }

            if (start == end && Visual != TextVisual.Lines)
            {
                return null;
            }

            return new TextSelection(start, end);
        }
    }

    /// <summary>True while some text is selected.</summary>
    public bool HasSelection => Selection is not null;

    /// <summary>The column of the selection's other end on the cursor's line; null without an anchor.</summary>
    public int? AnchorColumn => _anchor?.Column;

    /// <summary>Selects from a column of the cursor's line to the cursor, as a one-line field restores it.</summary>
    /// <param name="column">The column, on a character boundary.</param>
    public void SelectFrom(int column) => _anchor = new TextPosition(CursorRow, column);

    /// <summary>
    /// The first line a change made now could touch: the cursor's line, or the line the selection starts on.
    /// </summary>
    public int ChangeStartRow => Math.Min(CursorRow, Selection?.Start.Row ?? CursorRow);

    /// <summary>
    /// The selected text with lines joined by <c>\n</c>; a selection of whole lines ends with one. Empty when nothing is
    /// selected.
    /// </summary>
    public string SelectedText
    {
        get
        {
            if (Selection is not { } selection)
            {
                return string.Empty;
            }

            var text = TextBetween(selection.Start, selection.End);

            return Visual == TextVisual.Lines && !text.EndsWith(NewLine) ? $"{text}{NewLine}" : text;
        }
    }

    /// <summary>Drops the selection and leaves the cursor where it is.</summary>
    public void ClearSelection() => EndVisual();

    /// <summary>Starts a Normal mode selection at the cursor, or changes the kind of the open one.</summary>
    /// <param name="visual">Characters or lines.</param>
    public void StartVisual(TextVisual visual)
    {
        _anchor ??= new TextPosition(CursorRow, CursorColumn);
        Visual = visual;
    }

    /// <summary>Ends any selection.</summary>
    public void EndVisual()
    {
        _anchor = null;
        Visual = TextVisual.None;
    }

    /// <summary>
    /// Deletes the selected text and puts the cursor where it started; false when nothing is selected.
    /// </summary>
    public bool DeleteSelection()
    {
        if (Selection is not { } selection)
        {
            EndVisual();

            return false;
        }

        if (Visual == TextVisual.Lines)
        {
            ReplaceSelectedLines([]);

            return true;
        }

        var start = selection.Start;
        var end = selection.End;
        EndVisual();
        _lines[start.Row] = $"{_lines[start.Row][..start.Column]}{_lines[end.Row][end.Column..]}";
        _lines.RemoveRange(start.Row + 1, end.Row - start.Row);
        MoveTo(start.Row, start.Column);

        return true;
    }

    /// <summary>
    /// Replaces the lines of an open whole-line selection with <paramref name="replacement"/> and puts the cursor on the
    /// first of them; an empty replacement removes the lines. Control characters are dropped as typing drops them. Does nothing without such a selection.
    /// </summary>
    /// <param name="replacement">The new lines.</param>
    public void ReplaceSelectedLines(IReadOnlyList<string> replacement)
    {
        if (Visual != TextVisual.Lines || _anchor is not { } anchor)
        {
            return;
        }

        // By the rows of both ends: the selection's own end cannot name an empty last line.
        var first = Math.Min(anchor.Row, CursorRow);
        var last = Math.Max(anchor.Row, CursorRow);
        ReplaceLines(first, last - first + 1, [.. replacement.Select(WithoutControls)]);
        SetCursor(Math.Min(first, _lines.Count - 1), 0);
    }

    /// <summary>Selects the whole text, the caret at its end.</summary>
    public void SelectAll()
    {
        EndVisual();
        MoveTo(0, 0);
        ExtendWith(() => MoveTo(_lines.Count - 1, _lines[^1].Length));
    }

    /// <summary>Selects the cursor's line (a triple click while typing): the line and its break.</summary>
    public void SelectLineAtCursor()
    {
        EndVisual();
        var row = CursorRow;
        MoveTo(row, 0);
        var isLast = row == _lines.Count - 1;
        ExtendWith(() => MoveTo(isLast ? row : row + 1, isLast ? _lines[row].Length : 0));
    }

    /// <summary>
    /// Extends the selection to where the pointer is (a drag): the selection starts at the cursor when none exists.
    /// </summary>
    /// <param name="row">Zero-based line, clamped to the text.</param>
    /// <param name="displayColumn">Display column in that line.</param>
    public void ExtendTo(int row, int displayColumn) => ExtendWith(() => PlaceCursor(row, displayColumn));

    /// <summary>Selects the run of word characters, symbols or whitespace at the cursor (a double-click).</summary>
    public void SelectWordAtCursor()
    {
        var range = WordBoundaries.Around(_lines[CursorRow], CursorColumn);
        MoveTo(CursorRow, range.Start);
        ExtendWith(() => MoveTo(CursorRow, range.End));
    }

    // Runs a cursor move that keeps or starts the selection at the cursor's old place.
    private void ExtendWith(Action move)
    {
        var anchor = _anchor ?? new TextPosition(CursorRow, CursorColumn);
        move();
        _anchor = anchor;
    }

    private void DropAnchorOutsideVisual()
    {
        if (Visual == TextVisual.None)
        {
            _anchor = null;
        }
    }

    // The place after the element at a position (the line break counts as one).
    private TextPosition After(TextPosition position)
    {
        var line = _lines[position.Row];
        if (position.Column < line.Length)
        {
            return position with { Column = NextBoundary(line, position.Column) };
        }

        return position.Row < _lines.Count - 1 ? new TextPosition(position.Row + 1, 0) : position;
    }

    private string TextBetween(TextPosition start, TextPosition end)
    {
        if (start.Row == end.Row)
        {
            return _lines[start.Row][start.Column..end.Column];
        }

        var parts = new List<string> { _lines[start.Row][start.Column..] };
        for (var row = start.Row + 1; row < end.Row; row++)
        {
            parts.Add(_lines[row]);
        }

        parts.Add(_lines[end.Row][..end.Column]);

        return string.Join(NewLine, parts);
    }

    private static bool IsBefore(TextPosition first, TextPosition second) =>
        first.Row < second.Row || (first.Row == second.Row && first.Column < second.Column);
}
