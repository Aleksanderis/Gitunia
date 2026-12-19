using Gitunia.Git.Watching.Models;

namespace Gitunia.Git.Watching;

public sealed partial class RepositoryWatcher
{
    private void FallBackToPollingLocked()
    {
        if (_isDisposed || _pollTimer is not null)
        {
            return;
        }

        StartPolling();
        // Anything may have been missed while the watchers were failing.
        EnqueueLocked(RepositoryChangeKinds.All);
    }

    private void StartPolling()
    {
        // Ends a watcher creation that runs outside the lock: it must neither publish nor release anything.
        _attempt++;
        ReleaseWatchers();

        // The first fingerprint is read off this thread (Start runs on the UI thread, the path may be slow) and outside the
        // lock; the first poll waits for it.
        var location = _location;
        _hasBaseline = false;
        _baseline = Task.Run(() => _fingerprintReader.Read(location));
        _pollInterval = _options.PollInterval;

        // One-shot: the next poll is scheduled when this one ends, so callbacks never overlap and the wait can change.
        _pollTimer = new Timer(_ => Poll(), null, _pollInterval, Timeout.InfiniteTimeSpan);
        _awaitsRefresh = false;
    }

    /// <summary>
    /// A refresh this watcher caused took <paramref name="took"/> (or failed or timed out, <paramref name="failed"/>): while the
    /// watcher polls, the next poll waits at least five times as long, and doubles for each failure in a row (#1307).
    /// It also acknowledges the status refresh a poll asked for: until it arrives, polls ask only for what the fingerprint
    /// shows changed, so a slow or failing status read is not queued again behind itself. No effect while the watcher watches files.
    /// </summary>
    public void RecordRefresh(TimeSpan took, bool failed)
    {
        lock (_gate)
        {
            _pollFailures = failed ? _pollFailures + 1 : 0;
            _pollInterval = RefreshBackoff.Interval(
                _options.PollInterval,
                _options.PollIntervalLimit,
                _options.PollBackoffFactor,
                took,
                _pollFailures);
            _awaitsRefresh = false;
            _acknowledgedRefreshes++;
            if (_pollTimer is not null && _isActive && !_isPolling)
            {
                // Measured from the end of the refresh, so the new wait applies to the very next poll.
                _pollTimer.Change(_pollInterval, Timeout.InfiniteTimeSpan);
            }
        }
    }

    /// <summary>The wait before the next poll while the watcher polls (grows after slow or failed refreshes, see <see cref="RecordRefresh"/>).</summary>
    public TimeSpan PollInterval
    {
        get
        {
            lock (_gate)
            {
                return _pollInterval;
            }
        }
    }

    private void ReleaseWatchers()
    {
        // Disposing can wait for in-flight handlers, which take the gate, so it happens off this thread.
        RetireWatchers([.. _watchers, .. _directoryWatchers.Values]);
        _watchers.Clear();
        _directoryWatchers.Clear();
        _watchedPaths.Clear();
        _budget.Release(_heldSlots);
        _heldSlots = 0;
    }

    private static void RetireWatchers(FileSystemWatcher[] retired)
    {
        // .NET on Linux never frees the inotify instance of a watcher whose directory was deleted while it was still
        // enabled (#1566). The caller may delete the directory next, so the watcher is stopped before returning, which removes the kernel watch at once (or, for a watcher started a
        // moment ago, as soon as .NET's reader thread runs, which then exits).
        // Stopping does not wait for handlers there; elsewhere it can, so it stays off this thread.
        if (OperatingSystem.IsLinux())
        {
            Disable(retired);
        }

        Task.Run(() =>
        {
            Disable(retired);
            foreach (var watcher in retired)
            {
                watcher.Dispose();
            }
        });
    }

    private static void Disable(FileSystemWatcher[] watchers)
    {
        foreach (var watcher in watchers)
        {
            watcher.EnableRaisingEvents = false;
        }
    }

    private void Poll()
    {
        int acknowledged;
        lock (_gate)
        {
            // A hidden tab does not poll: activating it polls at once (see SetActive).
            if (_isDisposed || !_isActive)
            {
                return;
            }

            _isPolling = true;
            acknowledged = _acknowledgedRefreshes;
        }

        var fingerprint = _fingerprintReader.Read(_location);
        var baseline = _baseline;
        var baselineValue = baseline is { IsCompleted: true } ? baseline.Result : default;
        if (baseline is { IsCompleted: false })
        {
            baselineValue = baseline.GetAwaiter().GetResult();
        }

        lock (_gate)
        {
            _isPolling = false;
            if (_isDisposed)
            {
                return;
            }

            if (!_hasBaseline && baseline == _baseline && baseline is not null)
            {
                _lastFingerprint = baselineValue;
                _hasBaseline = true;
            }

            if (!_hasBaseline)
            {
                // Polling was restarted meanwhile; the new baseline is read by the next poll.
                _pollTimer?.Change(_pollInterval, Timeout.InfiniteTimeSpan);
                return;
            }

            // Working tree edits cannot be seen cheaply, so a polling tab asks for a status refresh on every tick
            // (the refresher drops it when nothing differs), but not while the last one is still outstanding.
            // A refresh acknowledged while this poll was reading already covers the tick it would ask for.
            var kinds = _awaitsRefresh || acknowledged != _acknowledgedRefreshes
                ? RepositoryChangeKinds.None
                : RepositoryChangeKinds.WorkingTree;
            kinds |= fingerprint.ChangedKinds(_lastFingerprint);
            _lastFingerprint = fingerprint;
            _awaitsRefresh |= kinds != RepositoryChangeKinds.None;

            if (kinds != RepositoryChangeKinds.None)
            {
                EnqueueLocked(kinds);
            }

            _pollTimer?.Change(_pollInterval, Timeout.InfiniteTimeSpan);
        }
    }

    private void Enqueue(RepositoryChangeKinds kinds)
    {
        lock (_gate)
        {
            EnqueueLocked(kinds);
        }
    }

    private void EnqueueLocked(RepositoryChangeKinds kinds)
    {
        if (_isDisposed)
        {
            return;
        }

        var now = DateTime.UtcNow;
        if (_pending == RepositoryChangeKinds.None)
        {
            _pendingSince = now;
        }

        var wasPending = _pending != RepositoryChangeKinds.None;
        _pending |= kinds;
        if (!_isActive)
        {
            if (!wasPending)
            {
                _queueNotification(RaiseBecameStale);
            }

            return;
        }

        // Wait for quiet, but never longer than the maximum delay since the first event.
        var remaining = _options.MaximumDelay - (now - _pendingSince);
        var delay = remaining < _options.Debounce ? remaining : _options.Debounce;
        _debounceTimer.Change(delay < TimeSpan.Zero ? TimeSpan.Zero : delay, Timeout.InfiniteTimeSpan);
    }

    private void RaiseBecameStale() => BecameStale?.Invoke();

    private void OnDebounceElapsed()
    {
        RepositoryChangeKinds report;
        lock (_gate)
        {
            if (_isDisposed || !_isActive || _pending == RepositoryChangeKinds.None)
            {
                return;
            }

            report = _pending;
            _pending = RepositoryChangeKinds.None;
        }

        Changed?.Invoke(report);
    }
}
