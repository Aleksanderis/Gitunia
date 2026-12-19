using System.Threading.Channels;
using Gitunia.Platform.Watching;
using Xunit;

namespace Gitunia.Platform.Tests.Watching;

internal sealed class RecordingListener : IDirectoryWatchListener
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly Channel<ReportedChange> _changes = Channel.CreateUnbounded<ReportedChange>();

    public void OnChanged(string fullPath, bool isCreation) =>
        _changes.Writer.TryWrite(new ReportedChange(fullPath, isCreation));

    public void OnError(Exception exception) => _changes.Writer.TryComplete(exception);

    /// <summary>Reads changes until one for <paramref name="path"/> arrives, and returns those read.</summary>
    public Task<IReadOnlyList<ReportedChange>> ReadUntilAsync(string path) =>
        ReadUntilAsync(change => change.Path == path);

    /// <summary>
    /// Reads changes until <paramref name="path"/> is reported as created. Other reports for it may come first.
    /// </summary>
    public Task<IReadOnlyList<ReportedChange>> ReadUntilCreationAsync(string path) =>
        ReadUntilAsync(change => change.Path == path && change.IsCreation);

    private async Task<IReadOnlyList<ReportedChange>> ReadUntilAsync(Func<ReportedChange, bool> isLast)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(Limit);
        var read = new List<ReportedChange>();
        do
        {
            read.Add(await _changes.Reader.ReadAsync(timeout.Token));
        }
        while (!isLast(read[^1]));

        return read;
    }
}
