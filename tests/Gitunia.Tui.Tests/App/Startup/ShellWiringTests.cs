using Gitunia.Platform.Clipboard;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Gitunia.App;
using Gitunia.Core.Blame;
using Gitunia.Core.Input;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Keymap.Repeat;
using Gitunia.Core.Overlays;
using Gitunia.Core.Shell;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Tests.Fixtures;
using Gitunia.Platform;
using Gitunia.Platform.Terminal;
using Gitunia.Tui.App.Shell;
using Gitunia.Tui.Tests.Fakes;
using Gitunia.Tui.Rendering.Panes;
using Terminal.Gui.Drivers;
using Xunit;

namespace Gitunia.Tui.Tests.App.Startup;

/// <summary>A composed and wired shell on a headless driver reacting to a state change; the order of the state subscribers ShellWiring adds is pinned too.</summary>
[Trait("Os", "Platform")]
public sealed class ShellWiringTests : IDisposable
{
    private const int ScreenWidth = 120;
    private const int ScreenHeight = 30;

    private readonly string _root = Directory.CreateTempSubdirectory("gitunia-wiring-").FullName;
    private readonly ShellComposition _shell;
    private readonly List<string> _wired;

    public ShellWiringTests()
    {
        var capabilities = new ConsoleCapabilities(IsInteractive: true, Color: ColorDepth.TrueColor, Unicode: true);
        FixedThemeConfig.Write(Path.Combine(_root, "config"));
        _shell = new ShellComposition(
            TestGit.Services,
            new TestPlatform(_root, capabilities),
            capabilities,
            new TuiLaunch(DriverRegistry.Names.ANSI, _root));
        var before = Subscribers();
        new ShellWiring(_shell).Connect();
        _wired = [.. Subscribers().Skip(before.Count)];
    }

    public void Dispose()
    {
        _shell.Dispose();

        Directory.Delete(_root, true);
    }

    [Fact]
    public async Task WhenDisposedWithABodySearchRunning_ThenItWaitsForGitToEnd()
    {
        var searcher = new FakeCommitMessageSearcher
        {
            Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
            IgnoreCancellation = true,
        };
        var root = Path.Combine(_root, "search");
        var capabilities = new ConsoleCapabilities(IsInteractive: true, Color: ColorDepth.TrueColor, Unicode: true);
        FixedThemeConfig.Write(Path.Combine(root, "config"));
        var shell = new ShellComposition(
            TestGit.Services with { CommitMessages = searcher },
            new TestPlatform(root, capabilities),
            capabilities,
            new TuiLaunch(DriverRegistry.Names.ANSI, root));
        new ShellWiring(shell).Connect();
        using var repository = TestRepositories.Linear(1);
        var path = repository.WorkingTreePath;
        shell.Foundation.Host.Dispatch(
            new OpenRepositoryCommand(new RepositoryLocation(path, path, Path.Combine(path, ".git"), false, false)));
        var search = shell.Overlays.Search;
        Assert.True(search.TryExecute(ActionIds.SearchOpen, null));
        foreach (var character in "body:x")
        {
            search.HandleTextKey(new KeyEvent(character.ToString()));
        }

        Assert.True(SpinWait.SpinUntil(() => searcher.CallCount == 1, TimeSpan.FromSeconds(30)));
        var disposing = Task.Run(shell.Dispose, TestContext.Current.CancellationToken);
        try
        {
            // Well inside the shutdown bound: only the search, whose git has not ended, can keep the shutdown here.
            var first = await Task.WhenAny(disposing, Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken));
            Assert.NotSame(disposing, first);
        }
        finally
        {
            searcher.Gate.SetResult();
        }

        await disposing.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        Assert.True(searcher.Finished.Task.IsCompleted);
    }

    [Fact]
    public void WhenWired_ThenTheStateSubscribersRunInTheDocumentedOrder()
    {
        // Presenters subscribe in their constructors, the views one by one: the Changes presenter must run before
        // ApplyFocus, which needs the panes it shows. Swapping any two entries changes what the user sees.
        string[] expected =
        [
            "StashViewController.Reconcile",
            "OverlayPresenter.RefreshOnStateChange",
            "SidebarPresenter.Sync",
            "WorkingTreePresenter.Sync",
            "MainView.RefreshChrome",
            "GraphTabBinder.Sync",
            "PaneFocusCoordinator.ApplyFocus",
            "DetailPresenter.Follow",
            "PaneSizeDragger.OnStateChanged",
            "QuickJumpInput.CloseIfStale",
            "PickerPresenter.OnStateChanged",
        ];

        Assert.Equal(expected, _wired);
    }

    [Fact]
    public void WhenWired_ThenTheTerminalColourEventsReachTheFollowerAndARepaint()
    {
        var terminal = _shell.Foundation.Terminal;
        var colors = _shell.Effects.Colors;

        Assert.Contains("TerminalColorFollower.Receive", SubscribersOf(terminal, nameof(terminal.SequenceReceived)));
        Assert.Contains("TerminalColorFollower.FocusGained", SubscribersOf(terminal, nameof(terminal.FocusGained)));
        Assert.Contains("TerminalColorFollower.Restart", SubscribersOf(terminal, nameof(terminal.Resumed)));
        Assert.Equal(
            ["TerminalHost.ConfigurePalette", "MainView.RefreshPalette"],
            SubscribersOf(colors, nameof(colors.Changed)));
    }

    // Reads the backing field of a field-like event.
    private static List<string> SubscribersOf<
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.NonPublicFields)] T>(
        T source,
        string eventName)
    {
        var field = typeof(T).GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        var handler = (Delegate?)field.GetValue(source);

        return handler is null
            ? []
            : [.. handler.GetInvocationList().Select(entry => $"{entry.Target!.GetType().Name}.{entry.Method.Name}")];
    }

    private List<string> Subscribers()
    {
        // Reads the backing field of the field-like event; it must stay one (the assert names it if it does not).
        var field = typeof(Dispatcher).GetField("Changed", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        var handler = (Delegate?)field.GetValue(_shell.Foundation.Host);
        return handler is null
            ? []
            : [.. handler.GetInvocationList().Select(d => $"{d.Target!.GetType().Name}.{d.Method.Name}")];
    }

    [Fact]
    public void GivenAGraphTab_WhenOpeningTheWorkingTree_ThenTheChangesPaneIsShownAndFocused()
    {
        var host = _shell.Foundation.Host;
        var gitDirectory = Path.Combine(_root, ".git");
        host.Dispatch(new OpenRepositoryCommand(new RepositoryLocation(_root, gitDirectory, gitDirectory, false, false)));
        var tabId = host.Workspace.ActiveTabId!.Value;

        host.Dispatch(new TabCommand(tabId, new OpenWorkingTreeCommand()));

        var unstaged = _shell.Foundation.Panes.WorkingUnstaged;
        Assert.True(unstaged.Visible);
        Assert.True(unstaged.HasFocus);
    }

    [Fact]
    public void GivenTheChangesView_WhenTheResizeKeysRun_ThenTheListsResizeAndTheResetRestoresThem()
    {
        OpenChangesView();
        var automatic = ListColumns();

        PressAction(ActionIds.PaneWider);
        var wider = ListColumns();
        var repeatAfterStep = _shell.Keys.Repeat.Active;
        PressAction(ActionIds.PaneNarrower);
        PressAction(ActionIds.PaneNarrower);
        var narrower = ListColumns();
        PressAction(ActionIds.PaneResetSizes);

        Assert.True(wider > automatic);
        Assert.Equal(RepeatKind.Resize, repeatAfterStep?.Kind);
        Assert.True(narrower < automatic);
        Assert.Equal(automatic, ListColumns());
        Assert.Null(_shell.Foundation.Host.Workspace.ActiveTab!.View.WorkingListWidth);
    }

    [Fact]
    public void GivenTheChangesView_WhenAHeightKeyIsRefused_ThenNoRepeatModeStarts()
    {
        OpenChangesView();

        PressAction(ActionIds.PaneTaller);

        Assert.Null(_shell.Keys.Repeat.Active);
    }

    [Fact]
    public void GivenTheChangesView_WhenTheDividerIsDragged_ThenTheListsFollowThePointer()
    {
        OpenChangesView();
        var divider = _shell.Foundation.Geometry.WorkingDividerRect();

        _shell.Screen.SizeDragger.OnEdgeDragged(PaneEdge.WorkingLists, divider.X + 10, divider.Y);

        Assert.Equal(divider.X - 1 + 10, ListColumns());
        Assert.Equal(divider.X + 10, _shell.Foundation.Geometry.WorkingDividerRect().X);
    }

    [Fact]
    public void GivenTheChangesView_WhenTheDividerIsDraggedPastTheLimits_ThenTheWidthIsClamped()
    {
        OpenChangesView();

        _shell.Screen.SizeDragger.OnEdgeDragged(PaneEdge.WorkingLists, 1, 5);
        var narrowest = ListColumns();
        _shell.Screen.SizeDragger.OnEdgeDragged(PaneEdge.WorkingLists, ScreenWidth - 1, 5);
        var widest = ListColumns();

        Assert.Equal(PaneSizing.MinimumWorkingListWidth, narrowest);
        Assert.Equal(PaneSizing.MinimumDiffWidth, _shell.Foundation.Geometry.WorkingRects().Diff.Width);
        Assert.True(widest > narrowest);
    }

    private void OpenChangesView()
    {
        var host = _shell.Foundation.Host;
        var gitDirectory = Path.Combine(_root, ".git");
        host.Dispatch(new OpenRepositoryCommand(new RepositoryLocation(_root, gitDirectory, gitDirectory, false, false)));
        var window = _shell.Foundation.Chrome.Window;
        window.Width = ScreenWidth;
        window.Height = ScreenHeight;
        window.Layout();
        host.Dispatch(new ScreenResizedCommand(new ScreenExtent(ScreenWidth, ScreenHeight), DateTimeOffset.UnixEpoch));
        host.Dispatch(new TabCommand(host.Workspace.ActiveTabId!.Value, new OpenWorkingTreeCommand()));
    }

    [Fact]
    public void GivenTheBlameView_WhenUsingItsDropdown_ThenItShowsAndFlipsTheSwitchesAndAClickBesideItClosesIt()
    {
        using var repository = TestRepository.CreateCommitted("first", new TestFile("a.txt", "one\n"));
        var host = _shell.Foundation.Host;
        var gitDirectory = Path.Combine(repository.WorkingTreePath, ".git");
        host.Dispatch(new OpenRepositoryCommand(
            new RepositoryLocation(repository.WorkingTreePath, gitDirectory, gitDirectory, false, false)));
        var window = _shell.Foundation.Chrome.Window;
        window.Width = ScreenWidth;
        window.Height = ScreenHeight;
        window.Layout();
        host.Dispatch(new ScreenResizedCommand(new ScreenExtent(ScreenWidth, ScreenHeight), host.Clock.GetUtcNow()));
        host.Dispatch(new BlameOpenRequested("a.txt", repository.Head));

        PressAction(ActionIds.BlameOpenViewOptions);

        Assert.Equal(DefaultKeymap.ContextMenuView, _shell.Overlays.Cover.ViewName());
        Assert.Contains("Ignore whitespace: off", MenuText(), StringComparison.Ordinal);

        PressInMenu(ActionIds.CommandExecute);

        Assert.True(host.State.Shell.Blame.View!.ActiveOptions.IgnoreWhitespace);
        Assert.Equal(DefaultKeymap.BlameView, _shell.Overlays.Cover.ViewName());

        PressAction(ActionIds.BlameOpenViewOptions);
        Assert.Contains("Ignore whitespace: on", MenuText(), StringComparison.Ordinal);
        _shell.Keys.OverlayGestures.OnMenuClicked(2);

        Assert.True(host.State.Shell.Blame.View!.ActiveOptions.DetectMoves);

        PressAction(ActionIds.BlameOpenViewOptions);
        _shell.Keys.OverlayGestures.OnLineClicked(ScreenHeight / 2, 2);

        Assert.Equal(DefaultKeymap.BlameView, _shell.Overlays.Cover.ViewName());
        Assert.True(host.State.Shell.Blame.IsOpen);
    }

    private string MenuText() =>
        string.Join('\n', _shell.Keys.Overlays.CurrentFrame()!.Lines.Select(line => line.Text));

    private void PressInMenu(ActionId action) =>
        _shell.Foundation.Host.Dispatch(
            new ActionInvoked(action, null, new InputFocus(OverlayKind.ContextMenu, true)));

    private void PressAction(ActionId action) =>
        _shell.Foundation.Host.Dispatch(new ActionInvoked(action, null, new InputFocus(OverlayKind.None, true)));

    private int ListColumns() => _shell.Foundation.Geometry.WorkingRects().Unstaged.Width;

    private sealed class TestPlatform(string root, ConsoleCapabilities capabilities) : IPlatform
    {
        public string ConfigDirectory => Path.Combine(root, "config");

        public string StateDirectory => Path.Combine(root, "state");

        public ISystemClipboard Clipboard { get; } = new NoClipboard();

        public ConsoleCapabilities DetectConsole() => capabilities;

        public bool CanQueryColors(ConsoleCapabilities detected) => false;

        public TerminalColorAnswer? QueryColors(ConsoleCapabilities detected) => null;
    }
}
