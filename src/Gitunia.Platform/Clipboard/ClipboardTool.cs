namespace Gitunia.Platform.Clipboard;

/// <summary>A program that prints the clipboard.</summary>
/// <param name="Program">The program, looked up in the fully qualified entries of <c>PATH</c>.</param>
/// <param name="Arguments">Its arguments.</param>
/// <param name="DisplayVariable">The environment variable that must be set for it to reach a clipboard; null when none.</param>
public sealed record ClipboardTool(string Program, IReadOnlyList<string> Arguments, string? DisplayVariable = null);
