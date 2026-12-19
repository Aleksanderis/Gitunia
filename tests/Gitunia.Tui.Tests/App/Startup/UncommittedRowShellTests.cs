using Gitunia.App;
using Gitunia.Core.Input;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Mouse;
using Gitunia.Core.Overlays;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Commits.Models;
using Gitunia.Git.Refs.Models;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status.Models;
using Gitunia.Platform;
using Gitunia.Platform.Terminal;
using Gitunia.Tui.App.Shell;
using Gitunia.Tui.Views.Lists;
using Terminal.Gui.Drivers;
using Xunit;

namespace Gitunia.Tui.Tests.App.Startup;

/// <summary>The <c>Uncommitted changes</c> row in a composed and wired shell: key, mouse and commit actions (#1557).</summary>
public sealed class UncommittedRowShellTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("gitunia-uncommitted-").FullName;
    private readonly ShellComposition _shell;
    private readonly TabId _tabId;

    public UncommittedRowShellTests()
    {
        var capabilities = new ConsoleCapabilities(IsInteractive: true, Color: ColorDepth.TrueColor, Unicode: true);
        FixedThemeConfig.Write(Path.Combine(_root, "config"));
        _shell = new ShellComposition(
            TestGit.Services,
            new TestPlatform(_root, capabilities),
            capabilities,
            new TuiLaunch(DriverRegistry.Names.ANSI, _root));
        new ShellWiring(_shell).Connect();

        var gitDirectory = Path.Combine(_root, ".git");
        var location = new RepositoryLocation(_root, gitDirectory, gitDirectory, false, false);
        Host.Dispatch(new OpenRepositoryCommand(location));
        _tabId = Host.Workspace.ActiveTabId!.Value;
        LoadStatus(new StatusEntry(
            StatusEntryKind.Untracked,
            "a.txt",
            null,
            FileChangeKind.Unmodified,
            FileChangeKind.Unmodified,
            null,
            ConflictKind.None,
            null));
    }

    private Dispatcher Host => _shell.Foundation.Host;

    private TabViewMode Mode => Host.Workspace.ActiveTab!.View.Mode;

    public void Dispose()
    {
        _shell.Dispose();

        Directory.Delete(_root, true);
    }

    [Fact]
    public void GivenADirtyTree_WhenEnterRunsOnTheRow_ThenTheChangesViewOpensAndEscComesBackToTheRow()
    {
        var graph = _shell.Foundation.Panes.Graph;
        Assert.Equal(0, graph.SelectedItem);

        Press(ActionIds.GraphOpenDetails);
        var opened = Mode;
        Press(ActionIds.NavigateBack);

        Assert.Equal(TabViewMode.WorkingTree, opened);
        Assert.Equal(TabViewMode.History, Mode);
        Assert.Equal(0, graph.SelectedItem);
        Assert.Equal(1, Assert.IsType<GraphListSource>(graph.Source).LeadingRows);
    }

    [Fact]
    public void GivenADirtyTree_WhenTheRowIsDoubleClicked_ThenTheChangesViewOpens()
    {
        _shell.Keys.GestureRouter.OnGestured(DefaultKeymap.GraphView, MouseGesture.DoubleClick, null);

        Assert.Equal(TabViewMode.WorkingTree, Mode);
    }

    [Fact]
    public void GivenTheCursorOnTheRow_WhenACommitActionRuns_ThenItIsRefusedWithAMessage()
    {
        Press(ActionIds.BranchCreate);

        Assert.Equal(TabViewMode.History, Mode);
        Assert.Null(Host.State.Shell.Prompt);
        Assert.Equal(Core.Graph.UncommittedRow.Refusal, _shell.Foundation.Statuses.Log.Latest?.Text);
    }

    [Fact]
    public void GivenTheRow_WhenTheTreeBecomesClean_ThenTheRowIsGone()
    {
        LoadStatus();

        var source = Assert.IsType<GraphListSource>(_shell.Foundation.Panes.Graph.Source);
        Assert.Equal(0, source.LeadingRows);
        Assert.Equal(0, source.Count);
    }

    private void LoadStatus(params StatusEntry[] entries)
    {
        var branch = new StatusBranch(new HeadState(HeadKind.Branch, "main", null), null, null, null);
        var snapshot = new StatusSnapshot(branch, [.. entries], []);
        Host.Dispatch(new TabCommand(_tabId, new WorkingTreeLoadedCommand(snapshot)));
    }

    private void Press(ActionId action) =>
        Host.Dispatch(new ActionInvoked(action, null, new InputFocus(OverlayKind.None, true)));

    private sealed class TestPlatform(string root, ConsoleCapabilities capabilities) : IPlatform
    {
        public string ConfigDirectory => Path.Combine(root, "config");

        public string StateDirectory => Path.Combine(root, "state");

        public ConsoleCapabilities DetectConsole() => capabilities;

        public bool CanQueryColors(ConsoleCapabilities detected) => false;

        public TerminalColorAnswer? QueryColors(ConsoleCapabilities detected) => null;
    }
}
