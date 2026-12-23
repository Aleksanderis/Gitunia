namespace Gitunia.Tui.App.WorkingTree;

/// <summary>Where a pointer cell is in the commit message: the line and display column.</summary>
/// <param name="Line">Zero-based line.</param>
/// <param name="Column">Display column, sideways scroll included.</param>
public readonly record struct PointerTarget(int Line, int Column);
