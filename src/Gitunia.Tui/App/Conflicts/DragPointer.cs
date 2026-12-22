namespace Gitunia.Tui.App.Conflicts;

/// <summary>Where the pointer of a drag over the conflict editor was last.</summary>
/// <param name="Line">The frame line.</param>
/// <param name="Column">The frame column.</param>
public readonly record struct DragPointer(int Line, int Column);
