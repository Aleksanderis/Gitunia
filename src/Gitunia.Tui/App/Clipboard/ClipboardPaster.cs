using Gitunia.App;
using Gitunia.App.Status;
using Gitunia.Core.Text;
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
    public static readonly string NothingToPasteMessage =
        $"{UiTexts.Nothing("paste")}: the clipboard is empty or cannot be read.";

    public const string LastCopyMessage = "The system clipboard cannot be read: pasted the last copy made in Gitunia";

    /// <summary>Raised on the UI thread with the text to paste and whether it goes before the cursor.</summary>
    public event Action<string, bool>? Read;

    /// <summary>Starts a read.</summary>
    /// <param name="before">Passed on with the text.</param>
    public void Paste(bool before) => _ = PasteAsync(before);

    private async Task PasteAsync(bool before)
    {
        var text = await clipboard.ReadAsync(CancellationToken.None).ConfigureAwait(false);
        invoker.Post(() => Deliver(text, before));
    }

    private void Deliver(string? read, bool before)
    {
        var text = string.IsNullOrEmpty(read) ? copier.LastCopied : read;
        if (string.IsNullOrEmpty(text))
        {
            statuses.Warning(NothingToPasteMessage);

            return;
        }

        if (string.IsNullOrEmpty(read))
        {
            statuses.Post(LastCopyMessage);
        }

        Read?.Invoke(text, before);
    }
}
