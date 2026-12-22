using System.Drawing;

namespace Gitunia.Tui.Views;

/// <summary>The one-line field being typed, as a view draws it.</summary>
/// <param name="Caret">Where its caret is.</param>
/// <param name="Selection">Its selected text, empty without a selection.</param>
public readonly record struct FieldOnScreen(Point Caret, string Selection);
