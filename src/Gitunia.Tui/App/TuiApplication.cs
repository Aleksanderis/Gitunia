using Gitunia.Core.Workspaces;
using Gitunia.Core.Commits;
using Gitunia.App;
using Gitunia.App.Picker;
using Gitunia.App.Tabs;
using Gitunia.Git.Execution;
using Gitunia.Platform;
using Gitunia.Tui.App.Config;
using Gitunia.Tui.App.Shell;
using Gitunia.Tui.App.Startup;

namespace Gitunia.Tui.App;

/// <summary>
/// The entry of the terminal shell: composes the objects (<see cref="ShellComposition"/>), connects them
/// (<see cref="ShellWiring"/>), restores the session and runs the main loop. Keys go through the keymap engine, actions
/// become workspace commands, git results come back on the UI thread.
/// </summary>
public sealed class TuiApplication(GitServices services, ConsoleCapabilities detectedCapabilities, IPlatform platform)
{
    private static readonly TimeSpan ExistenceTimeout = TimeSpan.FromSeconds(5);

    /// <summary>Terminal.Gui driver to force (smoke tests); null picks the platform default.</summary>
    public string? DriverName { get; init; }

    /// <summary>Home directory for config paths and picker scans (smoke tests); null uses the user profile.</summary>
    public string? HomeDirectory { get; init; }

    /// <summary>The located git executable for terminal hand-offs (difftool, mergetool, credential retry).</summary>
    public string GitExecutable { get; init; } = GitExecutableLocator.BareName;

    /// <summary><c>--single</c>: the saved session is neither loaded nor written.</summary>
    public bool IsSingle { get; init; }

    /// <summary>Stop the main loop right after it starts, so a smoke test builds the shell and returns.</summary>
    public bool ExitAfterFirstIteration { get; init; }

    /// <summary>
    /// Smoke tests: receives the screen text after one forced draw in the first iteration (the loop stops right
    /// after). Only used with <see cref="ExitAfterFirstIteration"/>.
    /// </summary>
    public Action<string>? FrameCaptured { get; init; }

    /// <summary>
    /// Builds the shell while <paramref name="discovery"/> still runs, awaits it just before the first dispatch and runs
    /// the UI until the user quits.
    /// </summary>
    /// <param name="discovery">Resolves the repository to open on top of the restored session.</param>
    /// <exception cref="Gitunia.Git.Execution.Exceptions.GitException">
    /// Discovery failed: the shell (and the terminal driver) is disposed first, so the caller prints on the normal screen.
    /// </exception>
    public int Run(Task<StartupRepository> discovery)
    {
        using var shell = new ShellComposition(
            services,
            platform,
            detectedCapabilities,
            new TuiLaunch(DriverName, HomeDirectory, GitExecutable, IsSingle));
        new ShellWiring(shell).Connect();
        // Entry point of a synchronous Main: nothing else needs this thread, blocking is safe. A failure leaves through
        // the using above, which tears the terminal down before the caller prints the message.
        var repository = discovery.GetAwaiter().GetResult();
        Start(shell, repository);
        try
        {
            shell.Foundation.Terminal.Run(shell.Foundation.Chrome.Window);
        }
        finally
        {
            shell.Effects.StatusPoller.Dispose();
            shell.Effects.WorktreePoller.Dispose();
            shell.Effects.Persistence.Flush();
        }

        return 0;
    }

    private void Start(ShellComposition shell, StartupRepository repository)
    {
        var foundation = shell.Foundation;
        var host = foundation.Host;
        foundation.Terminal.StartTerminalReporting();
        if (foundation.Restored.Detail is { Length: > 0 } restoreNotice)
        {
            foundation.Statuses.Warning(restoreNotice);
        }

        if (repository.Notice is { } notice)
        {
            foundation.Statuses.Warning(notice);
        }

        ConfigStartup.Report(foundation.Config.Keymap.Problems, foundation.Statuses);
        host.Restore(foundation.Restored.Update);
        foreach (var (tabId, saved) in foundation.Restored.Drafts)
        {
            host.Dispatch(new CommitDraftRestored(tabId, saved));
        }

        // The restored tabs are not probed on the disk before the first frame; a dead path is marked missing a moment later.
        _ = new TabExistenceChecker(host, DiskDirectories.Instance, ExistenceTimeout)
            .Start(host.Workspace.Tabs, CancellationToken.None);
        shell.Effects.StatusPoller.Start();
        shell.Effects.WorktreePoller.Start();
        shell.Effects.AutoFetch.Start();
        if (repository.Location is { } location)
        {
            host.Dispatch(new OpenRepositoryCommand(location));
        }

        shell.Screen.Binder.Sync();
        if (host.Workspace.Tabs.IsEmpty)
        {
            shell.Panes.Picker.Open();
        }

        shell.Effects.Persistence.Start();
        shell.Effects.UpdateChecks.ScheduleFirstRequest();
        foundation.Panes.Graph.SetFocus();
        if (ExitAfterFirstIteration)
        {
            foundation.Terminal.StopAfterFirstFrame(FrameCaptured);
        }
    }
}
