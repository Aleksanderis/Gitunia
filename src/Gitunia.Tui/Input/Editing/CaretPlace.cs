namespace Gitunia.Tui.Input.Editing;

/// <summary>Where the typing caret is.</summary>
/// <param name="Surface">What the editor is drawn in.</param>
/// <param name="Column">Column in the surface.</param>
/// <param name="Row">Row in the surface.</param>
public readonly record struct CaretPlace(TextSurface Surface, int Column, int Row);
