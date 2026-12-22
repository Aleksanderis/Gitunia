using Gitunia.Core.Workspaces;

namespace Gitunia.Core.Clipboard;

/// <summary>
/// Read the system clipboard and paste it into the text editor that has the keys; the last copy made in Gitunia when
/// the clipboard cannot be read.
/// </summary>
public sealed record ReadClipboardEffect : WorkspaceEffect;
