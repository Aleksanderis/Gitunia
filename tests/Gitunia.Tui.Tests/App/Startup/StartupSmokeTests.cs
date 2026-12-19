using Gitunia.Git.Execution.Exceptions;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Tests.Fixtures;
using Gitunia.Platform;
using Gitunia.Platform.Terminal;
using Gitunia.Tui.App;
using Terminal.Gui.Drivers;
using Xunit;

namespace Gitunia.Tui.Tests.App.Startup;

/// <summary>
/// Builds the whole shell the way <c>Program.Main</c> does (every controller, presenter and event wire-up in
/// <see cref="TuiApplication.Run"/>) on a headless driver and draws its first frame once. Constructor-order crashes
/// (a null field used by a callback, a key controller used before it exists) throw here instead of on the first start.
/// </summary>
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

        var result = Start(directories, Task.FromResult<RepositoryLocation?>(location));

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("NORMAL", result.Frame);
        Assert.Contains("History", result.Frame);
    }

    [Fact]
    public void GivenNoRepositoryAndNoSession_WhenStartingTheShell_ThenTheFirstFrameShowsThePicker()
    {
        using var directories = new TempDirectories();

        var result = Start(directories, Task.FromResult<RepositoryLocation?>(null));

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
        var pending = new TaskCompletionSource<RepositoryLocation?>();
        _ = Task.Run(() => pending.SetResult(location), TestContext.Current.CancellationToken);

        var result = Start(directories, pending.Task);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("History", result.Frame);
    }

    [Fact]
    public void GivenDiscoveryFails_WhenStartingTheShell_ThenTheFailureReachesTheCallerAndANewShellStarts()
    {
        using var directories = new TempDirectories();
        var failed = Task.FromException<RepositoryLocation?>(new GitException("not a git repository"));

        var exception = Assert.Throws<GitException>(() => Start(directories, failed));

        Assert.Equal("not a git repository", exception.Message);

        // The terminal driver was shut down with the shell: a second shell starts and draws.
        var next = Start(directories, Task.FromResult<RepositoryLocation?>(null));
        Assert.Contains("no repository open", next.Frame);
    }

    private static StartResult Start(TempDirectories directories, Task<RepositoryLocation?> discovery)
    {
        var capabilities = new ConsoleCapabilities(IsInteractive: true, Color: ColorDepth.TrueColor, Unicode: true);
        var platform = new TestPlatform(directories, capabilities);
        FixedThemeConfig.Write(platform.ConfigDirectory);
        var frame = string.Empty;
        var application = new TuiApplication(TestGit.Services, capabilities, platform)
        {
            HomeDirectory = directories.Root,
            DriverName = DriverRegistry.Names.ANSI,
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

        public ConsoleCapabilities DetectConsole() => capabilities;

        public bool CanQueryColors(ConsoleCapabilities detected) => false;

        public TerminalColorAnswer? QueryColors(ConsoleCapabilities detected) => null;
    }
}
