using Gitunia.Tui.Input;

namespace Gitunia.Tui.Views;

/// <summary>A view that may draw a one-line text field: it says where the field's caret is.</summary>
public interface IFieldCaretView
{
    /// <summary>The mouse on the view's field.</summary>
    FieldMouse FieldMouse { get; }

    /// <summary>The field, its caret in the view's own cells; null when the view draws no field being typed.</summary>
    FieldOnScreen? Field();

    /// <summary>
    /// The same as of the last draw. It costs nothing, for the caret that is placed in every main loop iteration.
    /// </summary>
    FieldOnScreen? DrawnField();
}
