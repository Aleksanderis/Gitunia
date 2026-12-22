using Gitunia.Core.Workspaces;

namespace Gitunia.Core.Clipboard;

/// <summary>
/// Read the system clipboard and paste it into the text editor that has the keys; the last copy made in Gitunia when
/// the clipboard cannot be read.
/// </summary>
/// <param name="Before">Passed on to the paste: before the cursor instead of after it.</param>
public sealed record ReadClipboardEffect(bool Before = false) : WorkspaceEffect;
