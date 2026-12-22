using Gitunia.App;
using Gitunia.App.Status;
using Gitunia.Core.Text;
using Gitunia.Platform.Clipboard;

namespace Gitunia.Tui.App.Clipboard;

/// <summary>
/// Reads the clipboard off the UI thread and raises <see cref="Read"/> on it with the text. It gives the last copy made
/// in Gitunia instead when the system clipboard cannot be read (over ssh, or without a clipboard tool), and when that
/// copy never reached it (a terminal that ignores OSC 52): a read shortly after the copy does not return the copied text,
/// and the clipboard has not changed since. A paste made before that second look is the copy itself, given at once: the
/// terminal may not have written it yet. A read that comes back after the focus moved is dropped.
/// </summary>
public sealed class ClipboardPaster
{
    public static readonly string NothingToPasteMessage =
        $"{UiTexts.Nothing("paste")}: the clipboard is empty or cannot be read.";

    public const string LastCopyMessage = "The system clipboard cannot be read: pasted the last copy made in Gitunia";

    public const string FocusMovedMessage = "Paste dropped: the focus moved while the clipboard was read";

    // Long enough for a terminal to have handled the OSC 52 write.
    private static readonly TimeSpan DefaultSettle = TimeSpan.FromMilliseconds(300);

    private readonly ISystemClipboard _clipboard;
    private readonly ClipboardCopier _copier;
    private readonly IUiInvoker _invoker;
    private readonly StatusReporter _statuses;
    private readonly TimeSpan _settle;

    // What the clipboard held before the last copy, or null when that copy reached it.
    private Task<string?>? _beforeCopy;

    /// <param name="clipboard">The system clipboard.</param>
    /// <param name="copier">Knows the last copy.</param>
    /// <param name="invoker">Gets back to the UI thread.</param>
    /// <param name="statuses">Says when there is nothing to paste.</param>
    /// <param name="settle">How long after a copy the clipboard is looked at again; null for the default.</param>
    public ClipboardPaster(
        ISystemClipboard clipboard,
        ClipboardCopier copier,
        IUiInvoker invoker,
        StatusReporter statuses,
        TimeSpan? settle = null)
    {
        _clipboard = clipboard;
        _copier = copier;
        _invoker = invoker;
        _statuses = statuses;
        _settle = settle ?? DefaultSettle;
        copier.Copying += text => _beforeCopy = BeforeUnlandedCopyAsync(clipboard.ReadAsync(CancellationToken.None), text);
    }

    /// <summary>Raised on the UI thread with the text to paste and whether it goes before the cursor.</summary>
    public event Action<string, bool>? Read;

    /// <summary>What takes a paste right now; equal values mean the same place. Read on the UI thread.</summary>
    public Func<object?> Target { get; set; } = static () => null;

    /// <summary>Starts a read.</summary>
    /// <param name="before">Passed on with the text.</param>
    public void Paste(bool before)
    {
        // Not waited for: keys typed during the wait would land before the pasted text.
        if (_beforeCopy is { IsCompleted: false })
        {
            Deliver(_copier.LastCopied, isUnchanged: false, before, Target());

            return;
        }

        _ = PasteAsync(before, Target());
    }

    private async Task<string?> BeforeUnlandedCopyAsync(Task<string?> before, string copied)
    {
        var previous = await before.ConfigureAwait(false);
        await Task.Delay(_settle).ConfigureAwait(false);
        var after = await _clipboard.ReadAsync(CancellationToken.None).ConfigureAwait(false);

        return after == copied ? null : previous;
    }

    private async Task PasteAsync(bool before, object? target)
    {
        var beforeCopy = _beforeCopy;
        var text = await _clipboard.ReadAsync(CancellationToken.None).ConfigureAwait(false);
        var previous = beforeCopy is null ? null : await beforeCopy.ConfigureAwait(false);
        var isUnchanged = previous is not null && text == previous;
        _invoker.Post(() => Deliver(text, isUnchanged, before, target));
    }

    private void Deliver(string? read, bool isUnchanged, bool before, object? target)
    {
        if (!Equals(target, Target()))
        {
            _statuses.Warning(FocusMovedMessage);

            return;
        }

        var isReadable = !string.IsNullOrEmpty(read);
        var text = isReadable && !isUnchanged ? read : _copier.LastCopied;
        if (string.IsNullOrEmpty(text))
        {
            _statuses.Warning(NothingToPasteMessage);

            return;
        }

        if (!isReadable)
        {
            _statuses.Post(LastCopyMessage);
        }

        Read?.Invoke(text, before);
    }
}
