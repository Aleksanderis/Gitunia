namespace Gitunia.Tui.App.Rebase;

/// <summary>Where the pointer of a drag over the reword box was last.</summary>
/// <param name="Line">The frame line.</param>
/// <param name="Column">The frame column.</param>
public readonly record struct RebasePointer(int Line, int Column);
