using Gitunia.App;
using Gitunia.App.Status;
using Gitunia.Platform.Clipboard;

namespace Gitunia.Tui.App.Clipboard;

/// <summary>
/// Reads the clipboard off the UI thread and raises <see cref="Read"/> on it with the text; the last copy made in
/// Gitunia when the system clipboard cannot be read (over ssh, or without a clipboard tool).
/// </summary>
/// <param name="clipboard">The system clipboard.</param>
/// <param name="copier">Knows the last copy.</param>
/// <param name="invoker">Gets back to the UI thread.</param>
/// <param name="statuses">Says when there is nothing to paste.</param>
public sealed class ClipboardPaster(
    ISystemClipboard clipboard,
    ClipboardCopier copier,
    IUiInvoker invoker,
    StatusReporter statuses)
{
    public const string NothingToPasteMessage = "Nothing to paste: the clipboard is empty or cannot be read.";

    /// <summary>Raised on the UI thread with the text to paste.</summary>
    public event Action<string>? Read;

    /// <summary>Starts a read.</summary>
    public void Paste() => _ = PasteAsync();

    private async Task PasteAsync()
    {
        var text = await clipboard.ReadAsync(CancellationToken.None).ConfigureAwait(false);
        invoker.Post(() => Deliver(text));
    }

    private void Deliver(string? read)
    {
        var text = string.IsNullOrEmpty(read) ? copier.LastCopied : read;
        if (string.IsNullOrEmpty(text))
        {
            statuses.Warning(NothingToPasteMessage);

            return;
        }

        Read?.Invoke(text);
    }
}
