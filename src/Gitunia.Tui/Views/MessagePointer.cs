namespace Gitunia.Tui.Views;

/// <summary>A click or drag on the text of the commit message box.</summary>
/// <param name="Column">The pointer's column in the text, left padding removed.</param>
/// <param name="Row">The pointer's row in the box.</param>
/// <param name="TextWidth">Text columns of the box.</param>
/// <param name="Extends">Shift was held.</param>
/// <param name="StartsDrag">The click is where a drag began.</param>
public readonly record struct MessagePointer(int Column, int Row, int TextWidth, bool Extends = false, bool StartsDrag = false);
