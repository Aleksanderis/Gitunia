using Gitunia.Platform.Watching;
using Xunit;

namespace Gitunia.Platform.Tests.Watching;

/// <summary>Holds the reporting thread at the first change until <see cref="Release"/>.</summary>
internal sealed class HeldListener : IDirectoryWatchListener, IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly ManualResetEventSlim _release = new();
    private readonly TaskCompletionSource _held = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _overflowed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _found = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile string? _awaited;

    public Task Held => _held.Task.WaitAsync(Limit, TestContext.Current.CancellationToken);

    public Task Overflowed => _overflowed.Task.WaitAsync(Limit, TestContext.Current.CancellationToken);

    public void OnChanged(string fullPath, bool isCreation)
    {
        if (_held.TrySetResult())
        {
            _release.Wait(Limit);
        }

        if (fullPath == _awaited)
        {
            _found.TrySetResult();
        }
    }

    public void OnError(Exception exception)
    {
        if (exception is InternalBufferOverflowException)
        {
            _overflowed.TrySetResult();
        }
    }

    public void Release() => _release.Set();

    /// <summary>Appends to <paramref name="path"/> and waits until a change of it is reported.</summary>
    public async Task WriteAndWaitAsync(string path)
    {
        _awaited = path;
        File.WriteAllText(path, "content");

        await _found.Task.WaitAsync(Limit, TestContext.Current.CancellationToken);
    }

    public void Dispose()
    {
        _release.Set();
        _release.Dispose();
    }
}
