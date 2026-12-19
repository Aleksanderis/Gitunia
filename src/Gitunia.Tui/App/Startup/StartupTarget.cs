namespace Gitunia.Tui.App.Startup;

/// <summary>The folder a start opens.</summary>
/// <param name="Path">The path to open, null for none.</param>
/// <param name="IsCurrentDirectory">
/// True when no path was given and <paramref name="Path"/> is the current directory: a failure to open it never stops
/// the app.
/// </param>
public sealed record StartupTarget(string? Path, bool IsCurrentDirectory);
