using Gitunia.App.Status;
using Gitunia.Core;
using Gitunia.App;
using Gitunia.Platform.Clipboard;
using Gitunia.Tui.App.Clipboard;
using Xunit;

namespace Gitunia.Tui.Tests.App.Clipboard;

[Trait("Os", "Platform")]
public class ClipboardPasterTests
{
    private readonly FakeClipboard _system = new();
    private readonly StatusReporter _statuses = new(new Dispatcher(AppState.Empty));
    private readonly ClipboardCopier _copier;
    private readonly ClipboardPaster _paster;
    private readonly List<(string Text, bool Before)> _pasted = [];
    private readonly Queue<Action> _posted = new();
    private object? _target = "commit box";

    public ClipboardPasterTests()
    {
        _copier = new ClipboardCopier(null, _statuses);
        _paster = new ClipboardPaster(_system, _copier, new DelegateUi(_posted.Enqueue), _statuses, TimeSpan.Zero)
        {
            Target = () => _target,
        };
        _paster.Read += (text, before) => _pasted.Add((text, before));
    }

    [Fact]
    public void GivenAnUnreadableClipboard_WhenPasting_ThenTheLastCopyIsPastedAndTheStatusSaysSo()
    {
        _copier.Copy("line\n", "1 line");

        Paste(before: true);

        Assert.Equal([("line\n", true)], _pasted);
        Assert.Equal(ClipboardPaster.LastCopyMessage, _statuses.Log.Latest?.Text);
    }

    [Fact]
    public void GivenACopyThatNeverReachedTheClipboard_WhenPasting_ThenTheCopyIsPasted()
    {
        _system.Text = "unrelated";
        _copier.Copy("mine", "4 characters");

        Paste(before: false);

        Assert.Equal([("mine", false)], _pasted);
    }

    [Fact]
    public void GivenACopyMadeElsewhereSince_WhenPasting_ThenTheClipboardIsPasted()
    {
        _system.Text = "old";
        _copier.Copy("mine", "4 characters");
        _system.Text = "newer";

        Paste(before: false);

        Assert.Equal([("newer", false)], _pasted);
    }

    [Fact]
    public void GivenACopyThatReachedTheClipboard_WhenTheOldTextIsCopiedAgainElsewhere_ThenThatTextIsPasted()
    {
        _system.Reads.Enqueue("url");
        _system.Reads.Enqueue("mine");
        _copier.Copy("mine", "4 characters");
        _system.Text = "url";

        Paste(before: false);

        Assert.Equal([("url", false)], _pasted);
    }

    [Fact]
    public void GivenACopyNotYetLookedAt_WhenPastingAtOnce_ThenTheCopyIsPastedBeforeTheCallReturns()
    {
        _system.Text = "old";
        _system.Held = new TaskCompletionSource<string?>();
        _copier.Copy("mine", "4 characters");

        _paster.Paste(before: false);

        Assert.Equal([("mine", false)], _pasted);
        Assert.Empty(_posted);
    }

    [Fact]
    public void GivenNothingCopiedAndAnEmptyClipboard_WhenPasting_ThenAWarningIsAllThatHappens()
    {
        Paste(before: false);

        Assert.Empty(_pasted);
        Assert.Equal(ClipboardPaster.NothingToPasteMessage, _statuses.Log.Latest?.Text);
    }

    [Fact]
    public void GivenTheFocusMovedDuringTheRead_WhenTheTextArrives_ThenItIsDropped()
    {
        _system.Text = "secret";
        _paster.Paste(before: false);
        _target = "a prompt";

        _posted.Dequeue()();

        Assert.Empty(_pasted);
        Assert.Equal(ClipboardPaster.FocusMovedMessage, _statuses.Log.Latest?.Text);
    }

    private void Paste(bool before)
    {
        _paster.Paste(before);
        _posted.Dequeue()();
    }

    private sealed class FakeClipboard : ISystemClipboard
    {
        public string? Text { get; set; }

        // Answers given once, before Text.
        public Queue<string> Reads { get; } = new();

        // While set, reads do not finish until it does.
        public TaskCompletionSource<string?>? Held { get; set; }

        public Task<string?> ReadAsync(CancellationToken cancellationToken) =>
            Held?.Task ?? Task.FromResult(Reads.TryDequeue(out var read) ? read : Text);
    }
}
