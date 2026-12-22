using System.Drawing;
using Gitunia.Tui.Input.Editing;
using Gitunia.Tui.Views;

namespace Gitunia.Tui.App.Shell;

/// <summary>Turns the caret of the focused text editor into a screen cell.</summary>
/// <param name="editors">The focused editor's caret.</param>
/// <param name="view">Where the surfaces are on the screen.</param>
public sealed class CaretPresenter(TextEditorInput editors, MainView view) : ICaretSource
{
    public Point? CaretOnScreen()
    {
        if (editors.Caret() is not { } caret)
        {
            return view.DrawnFieldOnScreen()?.Caret;
        }

        return view.ScreenPointOf(caret.Surface, caret.Column, caret.Row);
    }
}
