using Gitunia.Platform.Clipboard;
using Gitunia.Core.Config;
using Gitunia.Core.Persistence;
using Gitunia.Core.Workspaces;
using Gitunia.Git.Execution.Exceptions;
using Gitunia.Git.Tests.Fixtures;
using Gitunia.Platform;
using Gitunia.Platform.Terminal;
using Gitunia.Tui.App;
using Gitunia.Tui.App.Startup;
using Terminal.Gui.Drivers;
using Xunit;

namespace Gitunia.Tui.Tests.App.Startup;

/// <summary>
/// Builds the whole shell the way <c>Program.Main</c> does (every controller, presenter and event wire-up in
/// <see cref="TuiApplication.Run"/>) on a headless driver and draws its first frame once. Constructor-order crashes
/// (a null field used by a callback, a key controller used before it exists) throw here instead of on the first start.
/// </summary>
[Trait("Os", "Platform")]
public class StartupSmokeTests
{
    [Fact]
    public async Task GivenARepository_WhenStartingTheShell_ThenItDrawsTheFirstFrameWithStatusBarAndHistory()
    {
        using var repository = TestRepository.CreateCommitted("root", new TestFile("a.txt", "one\n"));
        using var directories = new TempDirectories();
        var location = await TestGit.Services.Discovery.DiscoverAsync(
            repository.WorkingTreePath,
            TestContext.Current.CancellationToken);

        var result = Start(directories, Task.FromResult(new StartupRepository(location)));

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("NORMAL", result.Frame);
        Assert.Contains("History", result.Frame);
    }

    [Fact]
    public void GivenNoRepositoryAndNoSession_WhenStartingTheShell_ThenTheFirstFrameShowsThePicker()
    {
        using var directories = new TempDirectories();

        var result = Start(directories, Task.FromResult(new StartupRepository(null)));

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("no repository open", result.Frame);
    }

    [Fact]
    public async Task GivenDiscoveryStillRunning_WhenStartingTheShell_ThenTheShellWaitsAndOpensTheRepository()
    {
        using var repository = TestRepository.CreateCommitted("root", new TestFile("a.txt", "one\n"));
        using var directories = new TempDirectories();
        var location = await TestGit.Services.Discovery.DiscoverAsync(
            repository.WorkingTreePath,
            TestContext.Current.CancellationToken);
        var pending = new TaskCompletionSource<StartupRepository>();
        _ = Task.Run(() => pending.SetResult(new StartupRepository(location)), TestContext.Current.CancellationToken);

        var result = Start(directories, pending.Task);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("History", result.Frame);
    }

    [Fact]
    public void GivenDiscoveryFails_WhenStartingTheShell_ThenTheFailureReachesTheCallerAndANewShellStarts()
    {
        using var directories = new TempDirectories();
        var failed = Task.FromException<StartupRepository>(new GitException("not a git repository"));

        var exception = Assert.Throws<GitException>(() => Start(directories, failed));

        Assert.Equal("not a git repository", exception.Message);

        // The terminal driver was shut down with the shell: a second shell starts and draws.
        var next = Start(directories, Task.FromResult(new StartupRepository(null)));
        Assert.Contains("no repository open", next.Frame);
    }

    [Theory]
    [InlineData("""{ "theme": "dark" }""", true)]
    [InlineData("""{ "theme": "dark", "reloadSession": false }""", false)]
    public async Task GivenASavedSession_WhenStartingTheShell_ThenItsTabOpensOnlyWithSessionReloadOn(
        string config,
        bool reloads)
    {
        using var repository = TestRepository.CreateCommitted("root", new TestFile("a.txt", "one\n"));
        using var directories = new TempDirectories();
        await SaveSessionAsync(directories, repository.WorkingTreePath);

        var result = Start(directories, Task.FromResult(new StartupRepository(null)), config);

        Assert.Equal(reloads, result.Frame.Contains("History", StringComparison.Ordinal));
        Assert.Equal(!reloads, result.Frame.Contains("no repository open", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GivenASavedSession_WhenStartingWithARepository_ThenOnlyASingleRunSkipsTheSavedTabs(bool isSingle)
    {
        using var saved = TestRepository.CreateCommitted("saved", new TestFile("a.txt", "one\n"));
        using var opened = TestRepository.CreateCommitted("opened", new TestFile("a.txt", "two\n"));
        using var directories = new TempDirectories();
        await SaveSessionAsync(directories, saved.WorkingTreePath);
        var file = Path.Combine(directories.Root, "state", SessionStore.FileName);
        var before = await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken);
        var location = await TestGit.Services.Discovery.DiscoverAsync(
            opened.WorkingTreePath,
            TestContext.Current.CancellationToken);

        var result = Start(directories, Task.FromResult(new StartupRepository(location)), isSingle: isSingle);

        var tabBar = result.Frame.Split('\n')[0];
        Assert.Contains("History", result.Frame);
        Assert.Equal(!isSingle, tabBar.Contains(" 2 ", StringComparison.Ordinal));
        if (isSingle)
        {
            // Without --single the exit writes the file only when the workspace changed after the start: a matter of timing.
            Assert.Equal(before, await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken));
        }
    }

    private static async Task SaveSessionAsync(TempDirectories directories, string repositoryPath)
    {
        var location = await TestGit.Services.Discovery.DiscoverAsync(
            repositoryPath,
            TestContext.Current.CancellationToken);
        var opened = WorkspaceReducer.Reduce(Workspace.Empty, new OpenRepositoryCommand(location));
        using var store = new SessionStore(Path.Combine(directories.Root, "state"));
        await store.LoadAsync(TestContext.Current.CancellationToken);

        Assert.True(await store.SaveAsync(opened.Workspace, TestContext.Current.CancellationToken));
    }

    private static StartResult Start(TempDirectories directories, Task<StartupRepository> discovery, string? config = null, bool isSingle = false)
    {
        var capabilities = new ConsoleCapabilities(IsInteractive: true, Color: ColorDepth.TrueColor, Unicode: true);
        var platform = new TestPlatform(directories, capabilities);
        FixedThemeConfig.Write(platform.ConfigDirectory);
        if (config is not null)
        {
            File.WriteAllText(Path.Combine(platform.ConfigDirectory, ConfigLoader.FileName), config);
        }

        var frame = string.Empty;
        var application = new TuiApplication(TestGit.Services, capabilities, platform)
        {
            HomeDirectory = directories.Root,
            DriverName = DriverRegistry.Names.ANSI,
            IsSingle = isSingle,
            ExitAfterFirstIteration = true,
            FrameCaptured = text => frame = text,
        };

        var exitCode = application.Run(discovery);

        return new StartResult(exitCode, frame);
    }

    private sealed record StartResult(int ExitCode, string Frame);

    private sealed class TempDirectories : IDisposable
    {
        public string Root { get; } = Directory.CreateTempSubdirectory("gitunia-smoke-").FullName;

        public void Dispose() => Directory.Delete(Root, true);
    }

    private sealed class TestPlatform(TempDirectories directories, ConsoleCapabilities capabilities) : IPlatform
    {
        public string ConfigDirectory => Path.Combine(directories.Root, "config");

        public string StateDirectory => Path.Combine(directories.Root, "state");

        public ISystemClipboard Clipboard { get; } = new NoClipboard();

        public ConsoleCapabilities DetectConsole() => capabilities;

        public bool CanQueryColors(ConsoleCapabilities detected) => false;

        public TerminalColorAnswer? QueryColors(ConsoleCapabilities detected) => null;
    }
}
