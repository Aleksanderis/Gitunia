namespace Gitunia.Tui.Views;

/// <summary>A view that may draw a one-line text field: it says where the field's caret is.</summary>
public interface IFieldCaretView
{
    /// <summary>The field, its caret in the view's own cells; null when the view draws no field being typed.</summary>
    FieldOnScreen? Field();
}
