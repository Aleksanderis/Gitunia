namespace Gitunia.Core.Editing;

// Undo and redo: whole changes (MarkUndoPoint) and, while typing, steps of a word each (BeginChange).
public sealed partial class MessageEditor
{
    private readonly List<RedoStep> _redo = [];
    private TextChangeKind _stepKind;
    private TextPosition _stepEnd;
    private EditorSnapshot? _sessionStart;
    private int _sessionDepth;

    /// <summary>Data of the host that undo and redo restore with the text; null for none.</summary>
    public IEditorCompanion? Companion { get; set; }

    /// <summary>Forgets every undo and redo point.</summary>
    public void ClearHistory()
    {
        _undo.Clear();
        _redo.Clear();
        _stepKind = TextChangeKind.None;
        _sessionStart = null;
    }

    /// <summary>
    /// Typing starts: what follows until <see cref="EndSession"/> is one change for Normal mode's undo, going back to the
    /// latest undo point. The word steps stay while typing goes on. A second call keeps the first start.
    /// </summary>
    public void BeginSession()
    {
        if (_sessionStart is null && _undo.Count > 0)
        {
            _sessionStart = _undo[^1];
            _sessionDepth = _undo.Count - 1;
        }
    }

    /// <summary>Typing ended: the steps since <see cref="BeginSession"/> become one.</summary>
    public void EndSession()
    {
        if (_sessionStart is { } start)
        {
            _sessionStart = null;
            if (_undo.Count > _sessionDepth)
            {
                _undo.RemoveRange(_sessionDepth, _undo.Count - _sessionDepth);
            }

            _undo.Add(start);
        }

        _stepKind = TextChangeKind.None;
        DropUndoPointIfUnchanged();
    }

    /// <summary>
    /// Call before a change made by typing: starts a new undo step unless it goes on from the change before (the same
    /// kind, or blanks after a word, with the cursor where that change left it).
    /// </summary>
    /// <param name="kind">What the change does.</param>
    public void BeginChange(TextChangeKind kind)
    {
        var goesOn = _undo.Count > 0
            && kind != TextChangeKind.Replace
            && (kind == _stepKind || (kind == TextChangeKind.Gap && _stepKind == TextChangeKind.Word))
            && _stepEnd == new TextPosition(CursorRow, CursorColumn);
        if (!goesOn)
        {
            MarkUndoPoint();
        }

        _redo.Clear();
        _stepKind = kind;
    }

    /// <summary>Call after the change <see cref="BeginChange"/> announced.</summary>
    public void EndChange() => _stepEnd = new TextPosition(CursorRow, CursorColumn);

    /// <summary>Remembers the text and cursor so <see cref="Undo"/> can return to them (the start of a change).</summary>
    public void MarkUndoPoint()
    {
        _redo.Clear();
        _stepKind = TextChangeKind.None;
        if (_undo.Count > 0 && _undo[^1].Lines.SequenceEqual(_lines))
        {
            _undo.RemoveAt(_undo.Count - 1);
        }

        _undo.Add(Capture());
        // A session's start is found by its depth, so nothing is dropped from below it while the session runs.
        if (_sessionStart is null && _undo.Count > MaximumUndo)
        {
            _undo.RemoveAt(0);
        }
    }

    /// <summary>Forgets the last undo point when the text still equals it (a change that changed nothing, e.g. <c>i</c> then <c>Esc</c>).</summary>
    public void DropUndoPointIfUnchanged()
    {
        if (_undo.Count > 0 && _undo[^1].Lines.SequenceEqual(_lines))
        {
            _undo.RemoveAt(_undo.Count - 1);
        }
    }

    /// <summary>Returns to the last undo point that differs from the text; false when there is none.</summary>
    public bool Undo()
    {
        while (_undo.Count > 0 && _undo[^1].Lines.SequenceEqual(_lines))
        {
            _undo.RemoveAt(_undo.Count - 1);
        }

        if (_undo.Count == 0)
        {
            return false;
        }

        var snapshot = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add(new RedoStep(Capture(), snapshot));
        Restore(snapshot);

        return true;
    }

    /// <summary>Returns to the text before the last <see cref="Undo"/>; false when there is nothing to redo.</summary>
    public bool Redo()
    {
        if (_redo.Count == 0)
        {
            return false;
        }

        var step = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
        if (!step.Expected.Lines.SequenceEqual(_lines))
        {
            _redo.Clear();

            return false;
        }

        _undo.Add(step.Expected);
        Restore(step.Target);

        return true;
    }

    private EditorSnapshot Capture() => new([.. _lines], CursorRow, CursorColumn, Companion?.Capture());

    private void Restore(EditorSnapshot snapshot)
    {
        EndVisual();
        _stepKind = TextChangeKind.None;
        _lines.Clear();
        _lines.AddRange(snapshot.Lines);
        MoveTo(snapshot.Row, snapshot.Column);
        if (snapshot.Companion is { } captured)
        {
            Companion?.Restore(captured);
        }
    }
}
