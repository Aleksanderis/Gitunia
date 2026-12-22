namespace Gitunia.Tui.Rendering.Styling;

/// <summary>The caret of a one-line field on a drawn line.</summary>
/// <param name="Column">Its column.</param>
/// <param name="Selection">The selected text of the field, empty without a selection.</param>
public readonly record struct LineCaret(int Column, string Selection);
