using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Watching.Models;
using Gitunia.Platform.Watching;
using Gitunia.Platform.Watching.Models;

namespace Gitunia.Git.Watching;

/// <summary>
/// The watcher set of one tab: directory watches (<see cref="IDirectoryWatching"/>) on the git directory, the common
/// directory (when linked), refs, linked worktrees' git directories and the working tree. Events are classified, merged
/// and debounced; <see cref="Changed"/> reports what may have changed. A background tab (<see cref="IsActive"/> false)
/// does not raise <see cref="Changed"/>: it keeps the pending changes and reports them when it is activated. When the
/// shared <see cref="WatchBudget"/> is exhausted, or a watcher cannot be created or fails, the tab polls instead.
/// <c>BecameStale</c> notifications go through an injectable queue (thread pool by default).
/// </summary>
public sealed partial class RepositoryWatcher : IDisposable
{
    private const int MaximumNewSubdirectories = 64;
    private const int RelistPasses = 2;

    // A Windows watcher holds its buffer in non-paged kernel memory. The working tree sees build output, so it keeps the
    // maximum; git directories see a few small files at a time.
    private const int WorkingTreeBufferSize = 64 * 1024;
    private const int GitDirectoryBufferSize = 16 * 1024;

    private readonly RepositoryLocation _location;
    private readonly WatchBudget _budget;
    private readonly RepositoryWatcherOptions _options;
    private readonly Action<Action> _queueNotification;
    private readonly object _gate = new();
    private readonly List<IDisposable> _watchers = [];
    private readonly HashSet<string> _watchedPaths = new(StringComparer.Ordinal);
    private readonly Timer _debounceTimer;
    private readonly IWorkingTreeDirectoryLister? _directoryLister;
    private readonly Dictionary<string, IDisposable> _directoryWatchers = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _disposal = new();
    private Timer? _pollTimer;
    private TimeSpan _pollInterval;
    private int _pollFailures;
    private bool _awaitsRefresh;
    private bool _isPolling;
    private RepositoryChangeKinds _pending;
    private DateTime _pendingSince;
    private int _heldSlots;
    private bool _isActive = true;
    private bool _isStarted;
    private bool _isDisposed;
    private RepositoryFingerprintGroups _lastFingerprint;
    private bool _isRescanning;
    private bool _rescanAgain;
    private bool _hasScanned;
    private bool _usesRecursiveRoot;
    private readonly bool _perDirectory;
    private readonly IRepositoryFingerprintReader _fingerprintReader;
    private bool _hasBaseline;
    private Task<RepositoryFingerprintGroups>? _baseline;
    private Timer? _retryTimer;
    private int _attempt;
    private int _createdDirectoryWatchers;
    private int _acknowledgedRefreshes;
    private readonly Action? _creatingWatchers;
    private volatile HashSet<string>? _ignoredDirectories;
    private bool _isReloadingIgnored;
    private Task _ignoredReload = Task.CompletedTask;
    private Task _rescan = Task.CompletedTask;
    private bool _reloadIgnoredAgain;
    private Timer? _ignoredTimer;
    private bool _ignoredReloadDue;
    private readonly IDirectoryWatching _directoryWatching;
    private readonly bool _ownsDirectoryWatching;
    private readonly Listener _workingTreeRootListener;
    private readonly Listener _listener;

    public RepositoryWatcher(
        RepositoryLocation location,
        WatchBudget budget,
        RepositoryWatcherOptions options,
        Action<Action>? queueNotification = null,
        IWorkingTreeDirectoryLister? directoryLister = null,
        IRepositoryFingerprintReader? fingerprintReader = null,
        Action? creatingWatchers = null,
        IDirectoryWatching? directoryWatching = null)
    {
        _ownsDirectoryWatching = directoryWatching is null;
        _directoryWatching = directoryWatching ?? DirectoryWatching.CreateForCurrentSystem();
        _workingTreeRootListener = new Listener(this, isWorkingTreeRoot: true);
        _listener = new Listener(this, isWorkingTreeRoot: false);
        _creatingWatchers = creatingWatchers;
        _fingerprintReader = fingerprintReader ?? new DiskFingerprintReader();
        _directoryLister = directoryLister;
        _perDirectory = directoryLister is not null && options.UsesPerDirectoryWatching;
        _location = location;
        _budget = budget;
        _options = options;
        _queueNotification = queueNotification ?? (work => ThreadPool.QueueUserWorkItem(_ => work()));
        _debounceTimer = new Timer(_ => OnDebounceElapsed());
    }

    /// <summary>
    /// Raised with what may have changed (merged and debounced). Subscribe before <see cref="Start"/>: changes found
    /// before the first subscriber are not replayed. Runs on a thread pool thread (on the caller's thread for the
    /// report made by <see cref="SetActive"/>); handlers must not throw.
    /// </summary>
    public event Action<RepositoryChangeKinds>? Changed;

    /// <summary>The tab is visible: changes are reported as they happen.</summary>
    public bool IsActive
    {
        get
        {
            lock (_gate)
            {
                return _isActive;
            }
        }
    }

    /// <summary>The tab is in the background and changes are waiting to be reported on activation.</summary>
    public bool IsStale
    {
        get
        {
            lock (_gate)
            {
                return !_isActive && _pending != RepositoryChangeKinds.None;
            }
        }
    }

    /// <summary>
    /// Raised on a thread pool thread when a background tab turns stale (its first unreported change arrives), so callers and tests
    /// need not poll <see cref="IsStale"/>. Also raised when a tab with unreported changes is hidden. Not raised again until the changes were reported. Handlers must not throw.
    /// </summary>
    public event Action? BecameStale;

    /// <summary>The tab polls because no watcher slots were left or watching failed.</summary>
    public bool IsPolling
    {
        get
        {
            lock (_gate)
            {
                return _pollTimer is not null;
            }
        }
    }

    /// <summary>Number of ignored directories whose events the recursive working tree watcher drops (zero until git listed them).</summary>
    public int IgnoredDirectoryCount => _ignoredDirectories?.Count ?? 0;

    /// <summary>
    /// Number of watches this tab currently holds, the per-directory ones of the working tree not included.
    /// </summary>
    public int WatcherCount
    {
        get
        {
            lock (_gate)
            {
                return _watchers.Count;
            }
        }
    }

    /// <summary>
    /// How many directory watchers were created in total, kept or retired again. Every one takes an inotify watch
    /// while it exists, so tests use it to check that creation stays within the per-tab cap.
    /// </summary>
    public int CreatedDirectoryWatcherCount => Volatile.Read(ref _createdDirectoryWatchers);

    /// <summary>
    /// Number of non-ignored working tree directories watched one by one
    /// (zero when the working tree is watched recursively).
    /// </summary>
    public int WorkingTreeDirectoryCount
    {
        get
        {
            lock (_gate)
            {
                return _directoryWatchers.Count;
            }
        }
    }

    /// <summary>
    /// Starts watching on a thread pool thread: creating the watchers and planning them touches the disk and can be slow on a network
    /// path, so the UI thread never does it. Completes when the watchers exist (or polling took over); a watcher disposed meanwhile
    /// is not an error.
    /// </summary>
    public Task StartAsync() => Task.Run(() =>
    {
        try
        {
            Start();
        }
        catch (ObjectDisposedException)
        {
            // Disposed before the pool thread got to it.
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // Nobody awaits this task: an unexpected failure must not leave the tab with neither watchers nor polling.
            lock (_gate)
            {
                if (!_isDisposed && _pollTimer is null)
                {
                    StartPolling();
                }
            }
        }
    });

    /// <summary>Starts watching on the calling thread (tests and callers that are already off the UI thread; the UI uses <see cref="StartAsync"/>).</summary>
    public void Start()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            if (_isStarted)
            {
                return;
            }

            _isStarted = true;
        }

        if (TryStartWatching() == WatchStart.Failed)
        {
            lock (_gate)
            {
                if (!_isDisposed && _pollTimer is null)
                {
                    StartPolling();
                }
            }
        }
    }

    private enum WatchStart
    {
        Started,
        Failed,
        Abandoned,
    }

    /// <summary>
    /// Plans and creates the watchers without holding the gate (the disk can be slow), so the UI-thread members that take it never
    /// wait for the creation. Only taking the slots and publishing the result happen under the lock. Failed: polling is needed
    /// instead (no slots, or a watcher could not be created). Abandoned: disposed or fell back to polling meanwhile.
    /// </summary>
    private WatchStart TryStartWatching()
    {
        var plan = CreatePlan();
        int attempt;
        lock (_gate)
        {
            if (_isDisposed || _pollTimer is not null)
            {
                return WatchStart.Abandoned;
            }

            if (!_budget.TryAcquire(plan.Count))
            {
                return WatchStart.Failed;
            }

            _heldSlots += plan.Count;
            attempt = _attempt;
        }

        var created = new List<IDisposable>(plan.Count);
        try
        {
            _creatingWatchers?.Invoke();
            foreach (var entry in plan)
            {
                created.Add(CreateWatcher(entry.Path, entry.IsRecursive));
            }
        }
        catch (Exception exception)
        {
            RetireWatchers([.. created]);
            if (!IsWatchFailure(exception))
            {
                // The caller's fallback gives the slots back.
                throw;
            }

            // Typically an inotify limit: give the slots back; the caller polls.
            lock (_gate)
            {
                // An attempt that Dispose or a fallback already ended has nothing to release (a newer one may hold slots now).
                if (attempt != _attempt)
                {
                    return WatchStart.Abandoned;
                }

                ReleaseWatchers();
            }

            return WatchStart.Failed;
        }

        lock (_gate)
        {
            if (_isDisposed || attempt != _attempt)
            {
                // The slots went back with Dispose or the fallback.
                RetireWatchers([.. created]);
                return WatchStart.Abandoned;
            }

            _watchers.AddRange(created);
            foreach (var entry in plan)
            {
                _watchedPaths.Add(entry.Path);
            }
        }

        if (UsesIgnoredSet && _location.WorkingTreePath is not null)
        {
            StartIgnoredTimer();
            RequestIgnoredReload();
        }

        RequestRescan();
        return WatchStart.Started;
    }

    /// <summary>Marks the tab visible or hidden. Activating reports everything that changed while it was hidden.</summary>
    public void SetActive(bool isActive)
    {
        RepositoryChangeKinds report;
        lock (_gate)
        {
            if (_isDisposed || _isActive == isActive)
            {
                return;
            }

            _isActive = isActive;
            if (!isActive && _pending != RepositoryChangeKinds.None)
            {
                _queueNotification(RaiseBecameStale);
            }

            if (isActive && _ignoredReloadDue)
            {
                _ignoredReloadDue = false;
                _queueNotification(RequestIgnoredReload);
            }

            if (isActive)
            {
                // Hidden tabs skip their polls: look again at once.
                // A poll that is running re-arms the timer itself.
                _awaitsRefresh = false;
                if (!_isPolling)
                {
                    _pollTimer?.Change(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
                }
            }

            if (!isActive || _pending == RepositoryChangeKinds.None)
            {
                return;
            }

            report = _pending;
            _pending = RepositoryChangeKinds.None;
            _debounceTimer.Change(Timeout.Infinite, Timeout.Infinite);
        }

        Changed?.Invoke(report);
    }

    /// <summary>
    /// Feeds a change into the same path as a file system event (merge, debounce, stale handling). For callers that know something
    /// changed without a file event, and for tests that need a deterministic trigger.
    /// </summary>
    public void ReportChange(RepositoryChangeKinds kinds)
    {
        if (kinds != RepositoryChangeKinds.None)
        {
            Enqueue(kinds);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _attempt++;
            _disposal.Cancel();
            ReleaseWatchers();
            _pollTimer?.Dispose();
            _pollTimer = null;
            _retryTimer?.Dispose();
            _retryTimer = null;
            _ignoredTimer?.Dispose();
            _ignoredTimer = null;
        }

        _debounceTimer.Dispose();
        _disposal.Dispose();
        if (_ownsDirectoryWatching)
        {
            _directoryWatching.Dispose();
        }
    }

    /// <summary>
    /// Ends when the directory listings that run git have ended. After <see cref="Dispose"/>, which cancels them without
    /// waiting, the git processes are then gone and the repository directory is free.
    /// </summary>
    public Task WhenStoppedAsync()
    {
        lock (_gate)
        {
            return Task.WhenAll(_ignoredReload, _rescan);
        }
    }

    /// <summary>Blocks until <see cref="WhenStoppedAsync"/> ends or the timeout has passed; true when it ended.</summary>
    public bool WaitForStop(TimeSpan timeout)
    {
        try
        {
            return WhenStoppedAsync().Wait(timeout < TimeSpan.Zero ? TimeSpan.Zero : timeout);
        }
        catch (AggregateException)
        {
            return true; // A faulted listing has ended all the same.
        }
    }

    private List<WatchTarget> CreatePlan()
    {
        var plan = new List<WatchTarget>();
        AddIfExists(plan, _location.GitDirectory, false);
        if (_location.IsLinkedWorktree)
        {
            AddIfExists(plan, _location.CommonDirectory, false);
        }

        AddIfExists(plan, Path.Combine(_location.CommonDirectory, "refs"), true);
        AddIfExists(plan, Path.Combine(_location.CommonDirectory, "worktrees"), true);

        // Reftable repositories write ref updates here (a flat directory); the git directory watcher is not recursive.
        AddIfExists(plan, Path.Combine(_location.CommonDirectory, RepositoryChangeClassifier.ReftableDirectory), false);
        if (_location.IsLinkedWorktree)
        {
            AddIfExists(plan, Path.Combine(_location.GitDirectory, RepositoryChangeClassifier.ReftableDirectory), false);
        }

        if (UsesIgnoredSet && _location.WorkingTreePath is not null)
        {
            // info/exclude lies in a subdirectory the (non-recursive) git directory watcher does not see.
            AddIfExists(plan, Path.Combine(_location.CommonDirectory, "info"), false);
        }

        if (_location.WorkingTreePath is not null)
        {
            AddIfExists(plan, _location.WorkingTreePath, !_perDirectory);
        }

        return plan;
    }

    private static void AddIfExists(List<WatchTarget> plan, string path, bool isRecursive)
    {
        if (Directory.Exists(path))
        {
            plan.Add(new WatchTarget(path, isRecursive));
        }
    }

    private IDisposable CreateWatcher(string path, bool isRecursive)
    {
        var isWorkingTreeRoot = isRecursive && IsWorkingTreeRoot(path);
        var request = new DirectoryWatchRequest(
            path,
            isRecursive,
            isWorkingTreeRoot ? WorkingTreeBufferSize : GitDirectoryBufferSize);

        return _directoryWatching.Watch(request, isWorkingTreeRoot ? _workingTreeRootListener : _listener);
    }

    private void HandleEvent(string fullPath, bool isCreation, bool isWorkingTreeRoot)
    {
        if (!isWorkingTreeRoot || !IsDroppedInWorkingTreeRoot(fullPath))
        {
            OnPathChanged(fullPath, isCreation);
        }
    }

    private bool IsWorkingTreeRoot(string path) =>
        _location.WorkingTreePath is { } root
        && string.Equals(
            Path.TrimEndingDirectorySeparator(path),
            Path.TrimEndingDirectorySeparator(root),
            OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Events the recursive working tree watcher drops: the git directory inside the tree (its own watchers cover what
    /// matters) and anything under an ignored directory (build output, dependencies).
    /// </summary>
    private bool IsDroppedInWorkingTreeRoot(string fullPath)
    {
        var comparison = OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var gitDirectory = Path.TrimEndingDirectorySeparator(_location.GitDirectory);
        if (fullPath.StartsWith(gitDirectory, comparison)
            && (fullPath.Length == gitDirectory.Length || IsSeparator(fullPath[gitDirectory.Length])))
        {
            return true;
        }

        var ignored = _ignoredDirectories;
        if (ignored is null || ignored.Count == 0)
        {
            return false;
        }

        // The ignored directory itself (created or deleted) counts too.
        var current = fullPath;
        while (!string.IsNullOrEmpty(current))
        {
            if (ignored.Contains(current))
            {
                return true;
            }

            current = Path.GetDirectoryName(current);
        }

        return false;
    }

    private static bool IsSeparator(char value) =>
        value == Path.DirectorySeparatorChar || value == Path.AltDirectorySeparatorChar;

    private bool UsesIgnoredSet => !_perDirectory && _directoryLister is not null;

    /// <summary>
    /// <c>core.excludesFile</c> (default or configured) lies outside every watched directory and its path is not known without
    /// reading the git config, so the set is re-read now and then; a hidden tab waits until it is shown.
    /// </summary>
    private void StartIgnoredTimer()
    {
        lock (_gate)
        {
            if (_isDisposed || _ignoredTimer is not null)
            {
                return;
            }

            var interval = _options.IgnoredReloadIntervalOrDefault;
            _ignoredTimer = new Timer(_ => OnIgnoredTimer(), null, interval, interval);
        }
    }

    private void OnIgnoredTimer()
    {
        lock (_gate)
        {
            if (_isDisposed || _pollTimer is not null)
            {
                // Polling reads no ignored set; a successful retry reads it again.
                return;
            }

            if (!_isActive)
            {
                _ignoredReloadDue = true;
                return;
            }
        }

        RequestIgnoredReload();
    }

    /// <summary>
    /// Reads the ignored directories on a pool thread. Requests that arrive while a read runs collapse into one more
    /// read after it, so a burst of <c>.gitignore</c> saves costs at most two git calls and the last edit always wins.
    /// </summary>
    private void RequestIgnoredReload()
    {
        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            if (_isReloadingIgnored)
            {
                _reloadIgnoredAgain = true;
                return;
            }

            _isReloadingIgnored = true;
            _ignoredReload = Task.Run(ReloadIgnoredDirectoriesAsync);
        }
    }

    private async Task ReloadIgnoredDirectoriesAsync()
    {
        var again = true;
        while (again)
        {
            try
            {
                await LoadIgnoredDirectoriesAsync();
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException)
            {
                // Disposed while listing.
            }
            finally
            {
                lock (_gate)
                {
                    again = _reloadIgnoredAgain && !_isDisposed;
                    _reloadIgnoredAgain = false;
                    _isReloadingIgnored = again;
                }
            }
        }
    }

    private async Task LoadIgnoredDirectoriesAsync()
    {
        var directories = await _directoryLister!.ListIgnoredAsync(_location.WorkingTreePath!, _disposal.Token);
        var comparer = OperatingSystem.IsLinux() ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;

        // A failed listing (null) empties the set: too many events are reported rather than a stale set hiding some.
        _ignoredDirectories = new HashSet<string>(
            (directories ?? []).Select(Path.TrimEndingDirectorySeparator),
            comparer);
    }

    /// <summary>
    /// Feeds a changed path into the handler a watcher event takes (for tests that need the effect of a burst of events at
    /// a known moment: the time an operating system takes to deliver them is not under the test's control, #1396).
    /// It enters below <c>HandleEvent</c>, so it skips the working-tree drop filter (<c>IsDroppedInWorkingTreeRoot</c>:
    /// ignored directories and the git directory): never use it to test that filter.
    /// </summary>
    public void ReportPathChange(string fullPath, bool isCreation = false) => OnPathChanged(fullPath, isCreation);

    /// <summary>Feeds an error into the path a watcher's <c>Error</c> event takes (for tests, which cannot raise the event).</summary>
    public void ReportWatcherError(Exception exception, bool fromWorkingTree = false) =>
        OnWatcherError(exception, fromWorkingTree);

    /// <summary>
    /// A buffer overflow only means events were lost (routine during an install or a build): report everything once and keep
    /// watching. Any other error ends watching; the tab polls and tries to watch again later.
    /// </summary>
    private void OnWatcherError(Exception? exception, bool fromWorkingTree)
    {
        if (exception is InternalBufferOverflowException)
        {
            // The working tree overflows during a build: asking for more than its own kind would re-read refs every 2 s.
            Enqueue(fromWorkingTree ? RepositoryChangeKinds.WorkingTree : RepositoryChangeKinds.All);
            RequestRescan();
            return;
        }

        lock (_gate)
        {
            if (_isDisposed || _pollTimer is not null)
            {
                return;
            }

            FallBackToPollingLocked();
            _retryTimer ??= new Timer(
                _ => RetryWatching(),
                null,
                _options.WatcherRetryIntervalOrDefault,
                Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>The watchers failed earlier: try to watch again; keep polling when that fails too.</summary>
    private void RetryWatching()
    {
        lock (_gate)
        {
            if (_isDisposed || _pollTimer is null)
            {
                return;
            }

            _pollTimer.Dispose();
            _pollTimer = null;
            _usesRecursiveRoot = false;
            _hasScanned = false;
        }

        var result = TryStartWatching();
        lock (_gate)
        {
            if (_isDisposed)
            {
                return;
            }

            if (result == WatchStart.Started && _pollTimer is null)
            {
                _retryTimer?.Dispose();
                _retryTimer = null;
                EnqueueLocked(RepositoryChangeKinds.All);
                return;
            }

            if (_pollTimer is null)
            {
                StartPolling();
            }

            _retryTimer?.Change(_options.WatcherRetryIntervalOrDefault, Timeout.InfiniteTimeSpan);
        }
    }
}
