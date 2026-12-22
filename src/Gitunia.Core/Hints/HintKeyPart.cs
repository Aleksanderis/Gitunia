namespace Gitunia.Core.Hints;

/// <summary>One key inside the key text of a hint.</summary>
/// <param name="Text">The characters shown for it (<c>Ctrl-h</c>, <c>j</c>, <c>←</c>).</param>
/// <param name="Start">The column of its first character in the key text.</param>
public readonly record struct HintKeyPart(string Text, int Start);
