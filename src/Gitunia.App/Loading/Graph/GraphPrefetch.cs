using Gitunia.Git.Repositories.Models;

namespace Gitunia.App.Loading.Graph;

/// <summary>
/// Starts the graph read of the repository given on the command line while discovery still resolves it (#1392): on
/// Windows a git process costs ~22 ms to start, so waiting for discovery put one serial spawn in front of the log. The
/// read runs from the given path (git finds the repository itself), which gives the same log as from the discovered
/// working tree or git directory. Only the location the owner confirms after a successful discovery can take it, once;
/// a failed discovery cancels it, and an unclaimed one expires. A read nobody takes is ended, not only cancelled: a
/// stream that waits for its consumer keeps git alive until it is disposed (<see cref="WaitForStop"/>).
/// </summary>
public sealed class GraphPrefetch : IDisposable
{
    /// <summary>How long an unclaimed read lives before it is cancelled.</summary>
    public static readonly TimeSpan DefaultExpiry = TimeSpan.FromSeconds(10);

    private readonly GraphLoader _loader;
    private readonly TimeSpan _expiry;
    private readonly TimeProvider _clock;
    private readonly Lock _gate = new();
    private readonly ShutdownTasks _ending = new();
    private PrefetchedGraph? _pending;
    private RepositoryLocation? _confirmed;

    /// <param name="loader">Streams the rows.</param>
    /// <param name="expiry">How long an unclaimed read lives; <see cref="DefaultExpiry"/> when null.</param>
    /// <param name="clock">Runs the expiry timer; tests pass a clock they move by hand.</param>
    public GraphPrefetch(GraphLoader loader, TimeSpan? expiry = null, TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        _loader = loader;
        _expiry = expiry ?? DefaultExpiry;
    }

    /// <summary>Starts the read from <paramref name="path"/>; does nothing when the path is not an existing directory.</summary>
    public void Start(string path)
    {
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return;
        }

        if (!Directory.Exists(fullPath))
        {
            return;
        }

        var source = new CancellationTokenSource(_expiry, _clock);
        var cut = new GraphCut();
        var provisional = new RepositoryLocation(fullPath, fullPath, fullPath, false, false);
        var batches = _loader.StreamCappedAsync(provisional, cut, source.Token).GetAsyncEnumerator(source.Token);

        // On a pool thread: the start of the async iterator runs up to its first await on the calling thread.
        var first = Task.Run(() => batches.MoveNextAsync().AsTask(), CancellationToken.None);
        var prefetched = new PrefetchedGraph(batches, first, cut, source);
        lock (_gate)
        {
            _pending = prefetched;

            // The expiry only cancels; this ends the read too. Runs at once when it has expired already.
            source.Token.Register(() => Expire(prefetched));
        }
    }

    /// <summary>Discovery succeeded: the read belongs to this repository.</summary>
    public void Confirm(RepositoryLocation location)
    {
        lock (_gate)
        {
            _confirmed = location;
        }
    }

    /// <summary>Discovery failed or the start is abandoned: cancels the read and ends it off this thread.</summary>
    public void Discard()
    {
        PrefetchedGraph? pending;
        lock (_gate)
        {
            pending = _pending;
            _pending = null;
            if (pending is not null)
            {
                End(pending);
            }
        }
    }

    public void Dispose() => Discard();

    /// <summary>
    /// Waits until the reads nobody took have ended (their git processes are gone, so the repository directory is free)
    /// or the timeout has passed. For the shutdown, after <see cref="Discard"/>; true when all have ended.
    /// </summary>
    public bool WaitForStop(TimeSpan timeout) => _ending.Wait(timeout);

    /// <summary>The read for <paramref name="location"/>, once, when it is the confirmed one and still alive.</summary>
    public PrefetchedGraph? Claim(RepositoryLocation location)
    {
        lock (_gate)
        {
            if (_pending is null || _confirmed is null || _confirmed != location || _pending.IsCancelled)
            {
                return null;
            }

            var claimed = _pending;
            _pending = null;
            _confirmed = null;
            claimed.KeepAlive();

            // The expiry may have fired between the check above and ending its timer.
            if (claimed.IsCancelled)
            {
                End(claimed);

                return null;
            }

            return claimed;
        }
    }

    private void Expire(PrefetchedGraph expired)
    {
        lock (_gate)
        {
            // A claimed or discarded read is no longer pending: its new owner ends it.
            if (ReferenceEquals(_pending, expired))
            {
                _pending = null;
                End(expired);
            }
        }
    }

    // Tracked under the gate, so a WaitForStop that follows a Discard on another thread sees it.
    private void End(PrefetchedGraph prefetched) => _ending.Run(() => EndAsync(prefetched));

    // The stream must not be disposed while its first step runs, so that step ends first.
    private static async Task EndAsync(PrefetchedGraph prefetched)
    {
        prefetched.Cancel();
        await ((Task)prefetched.First).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        try
        {
            await prefetched.Batches.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            prefetched.Dispose();
        }
    }
}
