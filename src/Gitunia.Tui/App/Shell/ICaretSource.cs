using System.Drawing;

namespace Gitunia.Tui.App.Shell;

/// <summary>Where the terminal's cursor should be shown as a text caret.</summary>
public interface ICaretSource
{
    /// <summary>The screen cell, null for no caret.</summary>
    Point? CaretOnScreen();
}
