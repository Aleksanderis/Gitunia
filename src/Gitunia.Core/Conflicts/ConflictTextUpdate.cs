using Gitunia.Core.Editing;

namespace Gitunia.Core.Conflicts;

/// <summary>The editor after a text editor event, and what the event asks for.</summary>
/// <param name="Editor">The conflict editor.</param>
/// <param name="Text">The result of the shared editor, null when the event did not reach it.</param>
public sealed record ConflictTextUpdate(ConflictEditorState Editor, TextEditResult? Text);
