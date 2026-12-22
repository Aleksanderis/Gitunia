namespace Gitunia.Platform.Clipboard;

/// <summary>Reads the system clipboard (writing goes to the terminal as OSC 52).</summary>
public interface ISystemClipboard
{
    /// <summary>
    /// The clipboard's text; null when it cannot be read (unsupported OS, no tool, no display) or holds no text. Never
    /// logged.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    Task<string?> ReadAsync(CancellationToken cancellationToken);
}
