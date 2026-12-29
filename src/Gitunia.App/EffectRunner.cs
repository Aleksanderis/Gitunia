using System.Diagnostics;
using Gitunia.Core.Keymap;
using Gitunia.Git.Discard;
using Gitunia.Git.Staging;
using Gitunia.App.Background;
using Gitunia.App.Branches;
using Gitunia.App.Commits;
using Gitunia.App.Compare;
using Gitunia.App.Conflicts;
using Gitunia.App.Creation;
using Gitunia.App.DiffPane;
using Gitunia.App.Discard;
using Gitunia.App.Ignore;
using Gitunia.App.Pick;
using Gitunia.App.Rebase;
using Gitunia.App.Integration;
using Gitunia.App.IssueLinks;
using Gitunia.App.Picker;
using Gitunia.App.FileHistory;
using Gitunia.App.Blame;
using Gitunia.App.Reflog;
using Gitunia.App.Settings;
using Gitunia.App.Sidebar;
using Gitunia.App.Remotes;
using Gitunia.App.Staging;
using Gitunia.App.Stash;
using Gitunia.App.Status;
using Gitunia.App.Sync;
using Gitunia.App.Tabs;
using Gitunia.App.Tabs.Models;
using Gitunia.App.Tags;
using Gitunia.App.Worktrees;
using Gitunia.Core;
using Gitunia.Core.Branches;
using Gitunia.Core.Clipboard;
using Gitunia.Core.Commits;
using Gitunia.Core.Compare;
using Gitunia.Core.Conflicts;
using Gitunia.Core.Creation;
using Gitunia.Core.Details;
using Gitunia.Core.DiffPane;
using Gitunia.Core.Discard;
using Gitunia.Core.Ignore;
using Gitunia.Core.Effects;
using Gitunia.Core.ExternalTools;
using Gitunia.Core.Input;
using Gitunia.Core.IssueLinks;
using Gitunia.Core.Jump;
using Gitunia.Core.Pick;
using Gitunia.Core.Integration;
using Gitunia.Core.Picker;
using Gitunia.Core.Prompts;
using Gitunia.Core.Rebase;
using Gitunia.Core.FileHistory;
using Gitunia.Core.Blame;
using Gitunia.Core.Reflog;
using Gitunia.Core.Settings;
using Gitunia.Core.Sidebar;
using Gitunia.Core.Remotes;
using Gitunia.Core.Staging;
using Gitunia.Core.Stash;
using Gitunia.Core.Sync;
using Gitunia.Core.Tags;
using Gitunia.Core.Updates;
using Gitunia.App.Updates;
using Gitunia.Core.Visual;
using Gitunia.Core.Shell;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Core.Worktrees;
using Gitunia.Git.Watching;
using Gitunia.Git.Watching.Models;
using Gitunia.Platform.Watching;
using Gitunia.Platform.Urls;

namespace Gitunia.App;

/// <summary>
/// Executes the effects the reducer returns and owns the per-tab sessions they create. A new feature adds one case
/// to <see cref="Run"/> that hands its effects to the feature's handler; results come back as commands through the
/// dispatcher. The switch ends in a throw, and a test checks that every concrete effect type has a case.
/// </summary>
/// <typeparam name="TSession">The session type the factory builds; the terminal layer adds its views to it.</typeparam>
public sealed partial class EffectRunner<TSession> : IDisposable, ITabSessions, IStatusRefresher
    where TSession : TabSession
{
    /// <summary>
    /// How many tabs, the active one included, keep their loaded graph; older tabs are evicted
    /// (docs/internal/performance.md, "Bounded memory").
    /// </summary>
    public const int DefaultWarmTabLimit = 5;

    private readonly GitServices _services;
    private readonly Dispatcher _host;
    private readonly ShellRoles _shell;
    private readonly KeyBindingTable? _keymap;
    private readonly RepoViewStore? _repoViews;
    private readonly TabCancellation _cancellation = new();
    private readonly BackgroundWork _background = new();
    private readonly CreationEffectHandler _creation;
    private readonly DiffPaneEffectHandler _diffPane;
    private readonly DiscardEffectHandler _discard;
    private readonly IgnoreEffectHandler _ignore;
    private readonly IntegrationEffectHandler _integration;
    private readonly IssueLinkEffectHandler _issueLinks;
    private readonly BranchEffectHandler _branches;
    private readonly CommitEffectHandler _commits;
    private readonly CompareEffectHandler _compare;
    private readonly ConflictEffectHandler _conflicts;
    private readonly ConflictOfferHandler _conflictOffers;
    private readonly PickerEffectHandler _picker;
    private readonly PickEffectHandler _pick;
    private readonly RebaseEffectHandler _rebase;
    private readonly RebaseEditorEffectHandler _rebaseEditor;
    private readonly FileHistoryEffectHandler _fileHistory;
    private readonly BlameEffectHandler _blame;
    private readonly ReflogEffectHandler _reflog;
    private readonly SettingsEffectHandler? _settings;
    private readonly SidebarEffectHandler _sidebar;
    private readonly CancellationTokenSource _shutdown = new();
    private readonly ShutdownTasks _loads = new();
    private readonly RemoteEffectHandler _remotes;
    private readonly StagingEffectHandler _staging;
    private readonly StashEffectHandler _stash;
    private readonly SyncEffectHandler _sync;
    private readonly TagEffectHandler _tags;
    private readonly UpdateCheckEffectHandler _updateCheck;
    private readonly WorktreeEffectHandler _worktrees;
    private readonly IUiInvoker _ui;
    private readonly WorkspaceBusySource _busy;
    private readonly StatusReporter _statuses;
    private readonly StatusAgingTimer _statusAging;
    private readonly ITabSessionFactory<TSession> _sessionFactory;
    private readonly TimeSpan _detailDebounce;
    private readonly TabSessionRegistry<TSession> _sessions;
    private readonly Dictionary<TabId, Action> _pendingLoads = [];
    private readonly Dictionary<TabId, TabRefresher> _refreshers = [];
    private readonly List<TabId> _recent = [];
    private readonly int _warmTabLimit;
    private readonly WatchBudget _watchBudget;
    private readonly IDirectoryWatching _directoryWatching;
    private readonly RepositoryWatcherOptions _watcherOptions;
    private readonly PollOptions _pollOptions;

    public EffectRunner(
        GitServices services,
        Dispatcher host,
        IUiInvoker ui,
        ITabSessionFactory<TSession> sessionFactory,
        EffectRunnerOptions<TSession>? options = null)
    {
        options ??= new EffectRunnerOptions<TSession>();
        _sessions = options.Sessions ?? new TabSessionRegistry<TSession>();
        var pickerServices = options.Picker ?? PickerServices.Default;
        var settings = options.Settings;
        _keymap = options.Keymap;
        _repoViews = options.RepoViews;
        _shell = options.ShellParts ?? (options.Shell is { } shell ? ShellRoles.From(shell) : ShellRoles.None);
        _branches = new BranchEffectHandler(services.Branches, host, _loads);
        _commits = new CommitEffectHandler(services.CommitWriter, host, options.Keymap, _loads);
        _compare = new CompareEffectHandler(this, host);
        _conflicts = new ConflictEffectHandler(
            services.Conflicts,
            services.ConflictWriter,
            services.ConflictRecreator,
            host,
            _loads);
        _conflictOffers = new ConflictOfferHandler(services.ConflictLeftovers, this, host, _loads);
        _creation = new CreationEffectHandler(services.Creator, pickerServices.Files, host, _loads);
        _diffPane = new DiffPaneEffectHandler(this);
        _discard = new DiscardEffectHandler(new PatchDiscarder(services.Diff, services.Discarder), this, host, _loads);
        _ignore = new IgnoreEffectHandler(services.IgnoreWriter, this, host, _loads);
        _picker = new PickerEffectHandler(services.Discovery, pickerServices.Files, host, pickerServices.Timings, _loads);
        _pick = new PickEffectHandler(services.Pick, services.PickCommits, host, _loads);
        _rebase = new RebaseEffectHandler(services.Rebase, services.QuickRebase, host, _loads);
        _rebaseEditor = new RebaseEditorEffectHandler(services.InteractiveRebase, services.CommitDetails, host, _loads);
        _fileHistory = new FileHistoryEffectHandler(services.FileHistory, services.Diff, host, _loads);
        _blame = new BlameEffectHandler(services.Blame, services.BlameStore, host, _loads);
        _reflog = new ReflogEffectHandler(services.Reflog, host, _loads);
        _settings = settings is null ? null : new SettingsEffectHandler(settings, host, _loads);
        _sidebar = new SidebarEffectHandler(this, host);
        _integration = IntegrationEffectHandler.Create(services, host, _loads);
        _issueLinks = new IssueLinkEffectHandler(new UrlOpener(), host);
        _remotes = new RemoteEffectHandler(services.RemoteManager, host, _loads);
        _staging = new StagingEffectHandler(
            services.IndexWriter,
            new PatchStager(services.Diff, services.IndexWriter),
            this,
            host,
            _loads);
        _stash = new StashEffectHandler(services.StashWriter, host, _loads);
        _sync = new SyncEffectHandler(services.Remote, services.RemoteManager, services.Ancestry, host, _loads);
        _sync.FetchEnded += OnFetchEnded;
        _tags = new TagEffectHandler(services.Tags, host, _loads);
        _updateCheck = new UpdateCheckEffectHandler(options.UpdateChecker, _background, host, _loads);
        _worktrees = new WorktreeEffectHandler(services.Worktrees, services.Discovery, host, _loads);
        _pollOptions = options.Poll ?? PollOptions.Default;
        _warmTabLimit = Math.Max(1, options.WarmTabLimit);
        _watcherOptions = options.Watcher ?? RepositoryWatcherOptions.Default;
        _watchBudget = new WatchBudget();
        _directoryWatching = DirectoryWatching.CreateForCurrentSystem();
        _detailDebounce = TimeSpan.FromMilliseconds(80);
        _services = services;
        _host = host;
        _ui = ui;
        _busy = new WorkspaceBusySource(host);
        _sessionFactory = sessionFactory;
        _statuses = options.Statuses ?? new StatusReporter(host);
        _statusAging = new StatusAgingTimer(host);
        host.EffectRaised += Run;
        host.Changed += OnHostChanged;
    }

    /// <summary>
    /// The bounded queue for background work (polls, prefetch, overview, issue links). Effects the user caused never wait
    /// in it.
    /// </summary>
    public BackgroundWork Background => _background;

    /// <summary>The sessions of the open tabs.</summary>
    public IEnumerable<TSession> Sessions => _sessions.Values;

    /// <summary>Cancels the running git work of every tab (a forced quit, #856).</summary>
    public void CancelAll()
    {
        _cancellation.CancelAll();
        foreach (var session in _sessions.Values)
        {
            session.Cancellation.Cancel(throwOnFirstException: false);
        }
    }

    /// <summary>The runtime session of an open tab, or null.</summary>
    public TSession? SessionOf(TabId tabId) => _sessions.GetValueOrDefault(tabId);

    TabSession? ITabSessions.Find(TabId tabId) => SessionOf(tabId);

    /// <summary>Manual refresh of a tab: reads everything again and reloads its graph. False when the tab has no watcher yet (not loaded).</summary>
    public bool Refresh(TabId tabId, bool announce = true, bool scrollToNewCommits = false)
    {
        if (!_refreshers.TryGetValue(tabId, out var refresher))
        {
            return false;
        }

        refresher.RefreshNow(announce, scrollToNewCommits);
        if (announce)
        {
            ReloadIssueLinks(tabId);
        }

        return true;
    }

    /// <summary>A fetch of a tab ended, not cancelled (the background fetch learns how it went).</summary>
    public event Action<FetchEnded>? FetchEnded
    {
        add => _sync.FetchEnded += value;
        remove => _sync.FetchEnded -= value;
    }

    /// <summary>The terminal gained focus: the active tab checks for outside changes at once.</summary>
    public void CheckActiveTabNow()
    {
        if (_host.Workspace.ActiveTabId is { } active && _refreshers.TryGetValue(active, out var refresher))
        {
            refresher.CheckNow();
        }
    }

    /// <summary>Re-reads the status of a tab after the index changed and runs <paramref name="applied"/> once the new state is in. False when the tab has no watcher yet.</summary>
    public bool RefreshStatus(TabId tabId, Action applied)
    {
        if (!_refreshers.TryGetValue(tabId, out var refresher))
        {
            return false;
        }

        refresher.RefreshStatus(applied);
        return true;
    }

    /// <inheritdoc />
    public void RefreshThen(TabId tabId, Action done)
    {
        _ui.Post(() =>
        {
            if (!RefreshStatus(tabId, done))
            {
                done();
            }
        });
    }

    public void Dispose()
    {
        var stopping = _refreshers.Values.ToArray();
        foreach (var refresher in stopping)
        {
            refresher.Dispose();
        }

        _refreshers.Clear();
        _directoryWatching.Dispose();
        _shutdown.Cancel();

        // The refreshes, the graph loads, the issue links, blame, the staging, discard, commit, branch, stash, remote, tag,
        // pick, rebase, conflict, sync, worktree, creation, picker and settings work and the stores may still run git or
        // file calls in the repositories: cancel all,
        // then wait for them within one shared bound.
        _cancellation.CancelAll();
        foreach (var session in _sessions.Values)
        {
            session.Cancellation.Cancel();
            session.CancelReads();
        }

        // A graph read started for the command line's repository that no tab took.
        _services.RepositoryLoader.DiscardPrefetch();

        var started = Stopwatch.GetTimestamp();
        foreach (var refresher in stopping)
        {
            refresher.WaitForStop(ShutdownTasks.DefaultWait - Stopwatch.GetElapsedTime(started));
        }

        _services.RepositoryLoader.WaitForPrefetchStop(ShutdownTasks.DefaultWait - Stopwatch.GetElapsedTime(started));
        _loads.Wait(ShutdownTasks.DefaultWait - Stopwatch.GetElapsedTime(started));
        _creation.CancelAndWait(ShutdownTasks.DefaultWait - Stopwatch.GetElapsedTime(started));
        _shutdown.Dispose();
        _cancellation.Dispose();
        _statusAging.Dispose();
        _background.Dispose();
    }

    /// <summary>
    /// Performs one effect. An exception a handler lets escape becomes an <see cref="EffectFailedCommand"/> so state
    /// never stays "running"; an effect type without a case is a programming error and is not swallowed.
    /// </summary>
    public void Run(AppEffect effect)
    {
        try
        {
            Perform(effect);
        }
        catch (Exception exception) when (exception is not UnhandledEffectException)
        {
            var text = $"Internal error ({exception.GetType().Name}): {exception.Message}";
            _host.Dispatch(FailureOf(effect, text));
        }
    }

    // A failed fetch is followed by no refresh, so the refresher stops expecting new commits from it (UI thread).
    private void OnFetchEnded(FetchEnded ended)
    {
        if (ended.Outcome != FetchOutcome.Succeeded)
        {
            _ui.Post(() => FetchFailed(ended.TabId));
        }
    }

    private void FetchFailed(TabId tabId)
    {
        if (_refreshers.TryGetValue(tabId, out var refresher))
        {
            refresher.FetchFailed();
        }
    }

    private void Perform(AppEffect effect)
    {
        switch (effect)
        {
            case BranchEffect branch:
                _branches.Handle(branch, _cancellation.TokenOf(branch.TabId));
                break;
            case CancelCommitEffect cancelCommit:
                _commits.Cancel(cancelCommit.TabId);
                break;
            case CancelLoadEffect cancel:
                Cancel(cancel);
                break;
            case CancelSyncEffect cancelSync:
                _sync.Cancel(cancelSync.TabId);
                break;
            case CommitReadEffect read:
                _commits.Handle(read, _cancellation.TokenOf(read.TabId));
                break;
            case CompareEffect compare:
                _compare.Handle(compare);
                break;
            case CheckConflictDiscardEffect check:
                _conflictOffers.Handle(check, _cancellation.TokenOf(check.TabId));
                break;
            case CheckConflictsLeftEffect check:
                _conflictOffers.Handle(check, _cancellation.TokenOf(check.TabId));
                break;
            case DiscardConflictEffect discardConflict:
                _conflictOffers.Handle(discardConflict, _cancellation.TokenOf(discardConflict.TabId));
                break;
            case SettleConflictEffect settle:
                _conflictOffers.Handle(settle, _cancellation.TokenOf(settle.TabId));
                break;
            case ConflictEffect conflict:
                _conflicts.Handle(conflict, _cancellation.TokenOf(conflict.TabId));
                break;
            case CopyBlameSelectionEffect copyBlame:
                if (_blame.CopyOf(copyBlame) is { } blameCopy)
                {
                    _shell.Copy.CopyToClipboard(blameCopy);
                }

                break;
            case CopyToClipboardEffect copy:
                _shell.Copy.CopyToClipboard(copy);
                break;
            case ReadClipboardEffect readClipboard:
                _shell.Copy.ReadClipboard(readClipboard);
                break;
            case CopyVisualRangeEffect copyRange:
                _shell.Copy.CopyVisualRange(copyRange);
                break;
            case CreationEffect creation:
                _creation.Handle(creation, _shutdown.Token);
                break;
            case DiffPaneEffect diffPane:
                _diffPane.Handle(diffPane);
                break;
            case DiscardEffect discard:
                _discard.Handle(discard, _cancellation.TokenOf(discard.TabId));
                break;
            case IgnoreEffect ignore:
                _ignore.Handle(ignore, _cancellation.TokenOf(ignore.TabId));
                break;
            case FileHistoryJumpEffect jump:
                _shell.Flow.JumpToFileHistoryCommit(jump);
                break;
            case FlushSessionEffect flush:
                _host.Dispatch(new SessionFlushed(_shell.Session.FlushSession(), flush.Force));
                break;
            case FollowStashCursorEffect:
                _shell.Stash.FollowStashCursor();
                break;
            case JumpToRowEffect jump:
                _shell.Cursor.JumpToRow(jump.Row);
                break;
            case LaunchExternalToolEffect tool:
                _shell.Tools.LaunchExternalTool(tool);
                break;
            case IntegrationEffect integration:
                _integration.Handle(integration, _cancellation.TokenOf(integration.TabId));
                break;
            case LeaveStashEffect:
                _shell.Stash.LeaveStash();
                break;
            case LoadRepositoryEffect load:
                StartLoad(load);
                break;
            case MoveCommitDraftEffect move:
                _host.Dispatch(new CommitDraftMoveRequested(move.Missing, move.Target));
                break;
            case MoveDetailCursorEffect cursor:
                _shell.Cursor.MoveDetailCursor(cursor.Row);
                break;
            case MoveDiffCursorEffect moveCursor:
                _shell.Cursor.MoveDiffCursor(moveCursor);
                break;
            case OfferTerminalRetryEffect offer:
                _shell.Copy.OfferTerminalRetry(offer.TabId, offer.Noun, offer.Arguments);
                break;
            case OpenFileContentEffect open:
                _shell.Flow.OpenFileContent(open.Row);
                break;
            case OpenUrlEffect openUrl:
                _issueLinks.Handle(openUrl);
                break;
            case PickerEffect picker:
                _picker.Handle(picker, _shutdown.Token);
                break;
            case PickEffect pick:
                _pick.Handle(pick, _cancellation.TokenOf(pick.TabId));
                break;
            case PostStatusEffect post:
                _host.Dispatch(new StatusPostedCommand(
                    KeyTokens.Resolve(post.Text, _keymap),
                    post.Severity,
                    _host.Clock.GetUtcNow(),
                    post.Detail is { } detail ? KeyTokens.Resolve(detail, _keymap) : null));
                break;
            case QuitEffect quit:
                if (quit.CancelWork)
                {
                    CancelAll();
                }

                _shell.Session.Quit();
                break;
            case RouteActionEffect route:
                _shell.Route.RouteAction(route);
                break;
            case RebaseEffect rebase:
                _rebase.Handle(rebase, _cancellation.TokenOf(rebase.TabId));
                break;
            case RebaseEditorEffect editor:
                _rebaseEditor.Handle(editor, _cancellation.TokenOf(editor.TabId));
                break;
            case ReadFileHistoryDiffEffect diff:
                _fileHistory.Handle(diff, _cancellation.TokenOf(diff.TabId));
                break;
            case ReadFileHistoryEffect history:
                _fileHistory.Handle(history, _cancellation.TokenOf(history.TabId));
                break;
            case StartBlameEffect blame:
                _blame.Start(blame, _cancellation.TokenOf(blame.TabId));
                break;
            case StopBlameEffect stopBlame:
                _blame.Stop(stopBlame);
                break;
            case FindBlameMatchEffect findBlame:
                _blame.Find(findBlame);
                break;
            case ReadReflogEffect read:
                _reflog.Handle(read, _cancellation.TokenOf(read.TabId));
                break;
            case RefreshTabEffect refresh:
                Refresh(refresh.TabId, refresh.Announce, refresh.ScrollToNewCommits);
                break;
            case ReflogEntryActionEffect entry:
                _shell.Flow.StartReflogEntryAction(entry);
                break;
            case RemoteEffect remote:
                _remotes.Handle(remote, _cancellation.TokenOf(remote.TabId));
                break;
            case RunCommitEffect commit:
                _commits.Handle(commit, _cancellation.TokenOf(commit.TabId));
                break;
            case RunTerminalRetryEffect retry:
                _shell.Copy.RunTerminalRetry(retry.TabId, retry.Noun, retry.Arguments);
                break;
            case ScheduleStatusAgingEffect aging:
                _statusAging.Schedule(aging.After);
                break;
            case SettingsEffect settings:
                PerformSettings(settings);
                break;
            case SettingsShellEffect settingsShell:
                PerformSettingsShell(settingsShell);
                break;
            case SelectGraphIndexEffect select:
                _shell.Cursor.SelectGraphIndex(select.Index);
                break;
            case SetKeyModeEffect mode:
                _host.Dispatch(new SetKeyModeCommand(mode.Mode));
                break;
            case ShowConfirmEffect confirm:
                ShowConfirm(confirm);
                break;
            case ReopenPromptEffect reopen:
                _host.Dispatch(new PromptReopenedCommand(reopen.Reason));
                break;
            case ShowPromptEffect prompt:
                _host.Dispatch(new PromptRequestedCommand(prompt.Request));
                break;
            case ShowStashEffect showStash:
                _shell.Stash.ShowStash(showStash.Row);
                break;
            case StageResolvedConflictEffect stage:
                _shell.Flow.StageResolvedConflict(stage);
                break;
            case StagingEffect staging:
                _staging.Handle(staging, _cancellation.TokenOf(staging.TabId));
                break;
            case StashEffect stash:
                _stash.Handle(stash, _cancellation.TokenOf(stash.TabId));
                break;
            case SyncEffect sync:
                if (sync is FetchEffect && _refreshers.TryGetValue(sync.TabId, out var fetching))
                {
                    fetching.FetchStarted();
                }

                _sync.Handle(sync, _cancellation.TokenOf(sync.TabId));
                break;
            case TagEffect tag:
                _tags.Handle(tag, _cancellation.TokenOf(tag.TabId));
                break;
            case CheckForUpdateEffect:
                _updateCheck.Handle(_shutdown.Token);
                break;
            case LocateGraphCommitEffect locateCommit:
                _sidebar.Locate(locateCommit);
                break;
            case LocateWorktreeEffect locate:
                _worktrees.Locate(locate, _cancellation.TokenOf(locate.TabId));
                break;
            case WorktreeEffect worktree:
                _worktrees.Handle(worktree, _cancellation.TokenOf(worktree.TabId));
                break;
            default:
                throw new UnhandledEffectException(effect);
        }
    }

}
