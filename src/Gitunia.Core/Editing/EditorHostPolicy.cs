namespace Gitunia.Core.Editing;

/// <summary>
/// What is a host's own about its text editor (see <see cref="EditorHosts"/>); the editing itself is the same in every
/// host.
/// </summary>
/// <param name="Escape">What Esc does with the typed text.</param>
public sealed record EditorHostPolicy(DraftPolicy Escape);
