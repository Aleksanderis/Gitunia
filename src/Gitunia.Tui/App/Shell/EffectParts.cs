using System.Diagnostics;
using Gitunia.Git.Watching;
using Gitunia.Core.Settings.Models;
using Gitunia.Core.Config;
using Gitunia.App.Worktrees;
using Gitunia.App;
using Gitunia.App.DiffPane;
using Gitunia.App.Settings;
using Gitunia.App.Sync;
using Gitunia.App.Updates;
using Gitunia.Platform.Updates;
using Gitunia.Core.Config.Models;
using Gitunia.Core.Settings;
using Gitunia.Git.Watching.Models;
using Gitunia.Tui.App.Config;
using Gitunia.Tui.App.Tabs;
using Gitunia.Tui.Search;

namespace Gitunia.Tui.App.Shell;

/// <summary>
/// The last stage: the effect runner with the effects only the terminal can perform, the session saving and the pollers
/// of the other tabs. The runner needs the shell effects at construction, and they need everything built before.
/// </summary>
public sealed class EffectParts : IDisposable
{
    private static readonly TimeSpan SaveDebounce = TimeSpan.FromMilliseconds(500);

    private readonly SearchController _search;

    /// <param name="foundation">The configuration, the state and the widgets.</param>
    /// <param name="panes">The controllers of the panes.</param>
    /// <param name="overlays">The prompts, whose search the shutdown ends.</param>
    /// <param name="keys">The key controller and the overlay controller.</param>
    /// <param name="handlers">The action handlers.</param>
    /// <param name="screen">The main view.</param>
    public EffectParts(
        ShellFoundation foundation,
        PaneParts panes,
        OverlayParts overlays,
        KeyParts keys,
        HandlerParts handlers,
        ScreenParts screen)
    {
        _search = overlays.Search;
        var host = foundation.Host;
        var statuses = foundation.Statuses;
        var terminal = foundation.Terminal;
        var configWriter = new ConfigWriter(foundation.Platform.ConfigDirectory);
        Persistence = new SessionPersistence(foundation.Store, host, SaveDebounce, statuses, terminal.Invoker);
        UpdateChecks = new UpdateCheckStarter(host, terminal, foundation.Config);
        AutoFetch = new AutoFetchScheduler(host, terminal.Invoker);
        AutoFetch.Configure(
            foundation.Config.Options.AutoFetch,
            TimeSpan.FromMinutes(foundation.Config.Options.AutoFetchMinutes));
        RepoViews = new RepoViewStore(foundation.Platform.StateDirectory, foundation.Config.Options.DiffView);
        Colors = new TerminalColorFollower(foundation.Config, terminal);
        var options = new OptionsApplier(
            foundation.Config,
            new OptionTargets(keys.Overlays, panes.Picker, terminal, screen.View, Colors, screen.Binder),
            foundation.SessionFactory,
            foundation.Registry,
            foundation.Panes,
            UpdateChecks,
            AutoFetch,
            RepoViews);
        var shell = new ShellRoles
        {
            Cursor = new CursorEffects(host, panes.WorkingDiff, panes.QuickJump, panes.Graph, panes.Detail),
            Stash = new StashEffects(panes.StashView, panes.Rows),
            Tools = new ToolEffects(handlers.Tools, handlers.ConfigEditor, configWriter, statuses, host),
            Copy = new CopyEffects(
                foundation.Clipboard,
                handlers.RangeCopier,
                handlers.Retry,
                host,
                foundation.Paster),
            Session = new SessionEffects(Persistence, terminal, options),
            Flow = new FlowEffects(handlers.Starters, handlers.Staging, host, statuses, panes.DiffPane),
            Route = handlers.Actions,
        };
        Runner = new EffectRunner<TerminalTabSession>(
            foundation.Services,
            host,
            terminal.Invoker,
            foundation.SessionFactory,
            new EffectRunnerOptions<TerminalTabSession>
            {
                Statuses = statuses,
                Watcher = WatcherOptionsFor(foundation.Config.Options),
                ShellParts = shell,
                Settings = CreateSettingsServices(foundation, configWriter),
                Sessions = foundation.Registry,
                RepoViews = RepoViews,
                Keymap = foundation.Config.Startup.Keymap.Table,
                UpdateChecker = CreateUpdateChecker(foundation),
            });
        Runner.FetchEnded += AutoFetch.OnFetchEnded;
        StatusPoller = new BackgroundStatusPoller(
            foundation.Services.Status,
            host,
            terminal.Invoker,
            background: Runner.Background);
        WorktreePoller = new WorktreeOverviewPoller(foundation.Services.Status, host, background: Runner.Background);
    }

    /// <summary>Follows the terminal's colours.</summary>
    public TerminalColorFollower Colors { get; }

    /// <summary>Asks for the update hint's check.</summary>
    public UpdateCheckStarter UpdateChecks { get; }

    /// <summary>The diff view choices remembered per repository.</summary>
    public RepoViewStore RepoViews { get; }

    /// <summary>Fetches the active tab in the background.</summary>
    public AutoFetchScheduler AutoFetch { get; }

    /// <summary>Saves the session with a debounce and at the end.</summary>
    public SessionPersistence Persistence { get; }

    /// <summary>Runs the effects the reducers return.</summary>
    public EffectRunner<TerminalTabSession> Runner { get; }

    /// <summary>Reads the status of the tabs that are not shown.</summary>
    public BackgroundStatusPoller StatusPoller { get; }

    /// <summary>Reads the overview of the worktrees.</summary>
    public WorktreeOverviewPoller WorktreePoller { get; }

    /// <inheritdoc />
    public void Dispose()
    {
        var started = Stopwatch.GetTimestamp();
        StatusPoller.Dispose();
        WorktreePoller.Dispose();
        AutoFetch.Dispose();
        _search.Dispose();
        Runner.Dispose();

        // The poller was cancelled first, so its read is usually gone by now; the waits share the bound the runner started.
        StatusPoller.WaitForStop(ShutdownTasks.DefaultWait - Stopwatch.GetElapsedTime(started));
        WorktreePoller.WaitForStop(ShutdownTasks.DefaultWait - Stopwatch.GetElapsedTime(started));
        AutoFetch.WaitForStop(ShutdownTasks.DefaultWait - Stopwatch.GetElapsedTime(started));
        _search.WaitForStop(ShutdownTasks.DefaultWait - Stopwatch.GetElapsedTime(started));
        RepoViews.WaitForWrites(ShutdownTasks.DefaultWait - Stopwatch.GetElapsedTime(started));
        RepoViews.Dispose();
        Persistence.Dispose();
    }

    // The address comes from the same variable as `gitunia update`; a bad one means no check, never a crash.
    private static UpdateChecker? CreateUpdateChecker(ShellFoundation foundation)
    {
        var configured = Environment.GetEnvironmentVariable(ReleaseClient.UrlVariable);
        var wanted = string.IsNullOrEmpty(configured) ? ReleaseClient.DefaultLatestReleaseUrl : configured;
        if (!Uri.TryCreate(wanted, UriKind.Absolute, out var latestUrl))
        {
            return null;
        }

        return new UpdateChecker(
            new UpdateCheckCache(foundation.Platform.StateDirectory),
            BuildVersion.Value,
            latestUrl,
            new InstallFactsReader(),
            TimeProvider.System);
    }

    private static SettingsServices CreateSettingsServices(ShellFoundation foundation, ConfigWriter configWriter)
    {
        var startup = foundation.Config.Startup;

        return new SettingsServices(
            configWriter,
            new SettingsEnvironment(
                foundation.Config.HomeDirectory,
                Directory.Exists,
                startup.Themes.Names,
                ConfigStartup.DefaultLabelCaps(foundation.Config.Capabilities)),
            SettingsRegistry.WithThemes(startup.Themes.Names),
            startup.Keymap.Table);
    }

    // Polling is the default; watching is opt-in and capped by the inotify watch limit (read at startup only).
    private static RepositoryWatcherOptions WatcherOptionsFor(ConfigOptions options)
    {
        var defaults = RepositoryWatcherOptions.Default;
        if (!options.WatchFiles)
        {
            return defaults;
        }

        var watches = InotifyLimit.ReadMaximumWatches();
        var cap = InotifyLimit.DirectoryCap(watches, defaults.MaximumWorkingTreeDirectories);

        return defaults with { UseFileWatchers = true, MaximumWorkingTreeDirectories = cap };
    }
}
