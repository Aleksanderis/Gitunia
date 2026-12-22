using Gitunia.Core.Keymap.Models;

namespace Gitunia.Core.Editing;

/// <summary>What happened to a text editor, the same for every host; <see cref="TextEditing"/> applies it.</summary>
public abstract record TextEditorEvent;

/// <summary>A key typed while editing.</summary>
/// <param name="Key">The key.</param>
public sealed record TextKeyTyped(KeyEvent Key) : TextEditorEvent;

/// <summary>An editor command from a key of the keymap, a hint or the mouse.</summary>
/// <param name="Command">The command.</param>
public sealed record TextCommandRun(TextCommand Command) : TextEditorEvent;

/// <summary>Text from the clipboard or the terminal's own paste.</summary>
/// <param name="Text">The text.</param>
/// <param name="Before">Outside typing: before the cursor instead of after it (<c>P</c>).</param>
public sealed record TextPasted(string Text, bool Before = false) : TextEditorEvent;

/// <summary>A click on the text.</summary>
/// <param name="Row">Zero-based line.</param>
/// <param name="Column">Display column in the line.</param>
/// <param name="Extends">Shift was held: the selection reaches here.</param>
/// <param name="StartsDrag">The button went down and moved: it places the cursor and does not start editing.</param>
public sealed record TextClicked(int Row, int Column, bool Extends = false, bool StartsDrag = false) : TextEditorEvent;

/// <summary>The pointer moved with the button held.</summary>
/// <param name="Row">Zero-based line.</param>
/// <param name="Column">Display column in the line.</param>
public sealed record TextDragged(int Row, int Column) : TextEditorEvent;

/// <summary>A double click: the word at a place.</summary>
/// <param name="Row">Zero-based line.</param>
/// <param name="Column">Display column in the line.</param>
public sealed record TextWordSelected(int Row, int Column) : TextEditorEvent;
