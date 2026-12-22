using Gitunia.Core.Graph;
using Gitunia.Core.Text;
using Gitunia.Core.Input;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Mouse;
using Gitunia.Core.Overlays;
using Gitunia.Core.Shell;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.App;
using Gitunia.Git.Operations.Models;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status.Models;
using Gitunia.Platform;
using Gitunia.Platform.Clipboard;
using Gitunia.Platform.Terminal;
using Gitunia.Tui.App;
using Gitunia.Tui.App.Shell;
using Gitunia.Tui.Rendering.Screen;
using Gitunia.Tui.Tests.Rendering.Graph;
using Gitunia.Tui.Views.Lists;
using Terminal.Gui.Drivers;
using Xunit;
using static Gitunia.Tui.Tests.Rendering.WorkingTree.WorkingTreeEntries;

namespace Gitunia.Tui.Tests.App.Startup;

/// <summary>The conflicts row in a composed and wired shell: the rows, their actions and the resolve hint (#1592).</summary>
[Trait("Os", "Platform")]
public sealed class ConflictRowShellTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("gitunia-conflict-row-").FullName;
    private readonly ShellComposition _shell;
    private readonly TabId _tabId;

    public ConflictRowShellTests()
    {
        _shell = Compose();
        _tabId = Host.Workspace.ActiveTabId!.Value;
    }

    private Dispatcher Host => _shell.Foundation.Host;

    private GraphListSource Source => Assert.IsType<GraphListSource>(_shell.Foundation.Panes.Graph.Source);

    public void Dispose()
    {
        _shell.Dispose();

        Directory.Delete(_root, true);
    }

    [Fact]
    public void GivenConflictsAndOtherChanges_WhenTheStatusLoads_ThenTheConflictsRowIsAboveTheUncommittedRow()
    {
        Load(Conflict("c.txt"), Modified("a.txt"));

        Assert.Equal(2, Source.LeadingRows);
        Assert.Equal(LeadingRowKind.Conflicts, Source.LeadingRowAt(0));
        Assert.Equal(LeadingRowKind.Uncommitted, Source.LeadingRowAt(1));
    }

    [Fact]
    public void GivenTheCursorOnTheUncommittedRow_WhenConflictsAppear_ThenItStaysOnThatRow()
    {
        Load(Modified("a.txt"));
        var list = _shell.Foundation.Panes.Graph;
        list.SelectedItem = 0;

        Load(Conflict("c.txt"), Modified("a.txt"));

        Assert.Equal(1, list.SelectedItem);
    }

    [Fact]
    public void GivenTheCursorOnTheConflictsRow_WhenTheConflictsAreResolved_ThenTheRowIsGone()
    {
        AppendCommits();
        Load(Conflict("c.txt"));
        _shell.Foundation.Panes.Graph.SelectedItem = 0;

        Load();

        Assert.Equal(0, Source.LeadingRows);
        Assert.Equal(0, _shell.Foundation.Panes.Graph.SelectedItem);
    }

    [Theory]
    [InlineData("graph.open-details")]
    [InlineData("menu.open-for-row")]
    public void GivenTheCursorOnTheConflictsRow_WhenItIsOpened_ThenTheEditorIsAskedToOpenTheFile(string action)
    {
        Load(Conflict("c.txt"));
        _shell.Foundation.Panes.Graph.SelectedItem = 0;

        Press(new ActionId(action));

        Assert.Equal(1, Host.State.Shell.Conflict.Generation);
    }

    [Fact]
    public void GivenTheConflictsRow_WhenItIsClicked_ThenTheEditorIsAskedToOpenTheFile()
    {
        Load(Conflict("c.txt"));

        _shell.Keys.GestureRouter.OnGestured(DefaultMouseMap.GraphConflictsRow, MouseGesture.Click, null);

        Assert.Equal(1, Host.State.Shell.Conflict.Generation);
    }

    [Fact]
    public void GivenTheCursorOnTheConflictsRow_WhenACommitActionRuns_ThenItIsRefusedNamingTheRow()
    {
        Load(Conflict("c.txt"));
        _shell.Foundation.Panes.Graph.SelectedItem = 0;

        Press(ActionIds.BranchCreate);

        Assert.Null(Host.State.Shell.Prompt);
        Assert.Equal(LeadingRow.Refusal(LeadingRowKind.Conflicts), _shell.Foundation.Statuses.Log.Latest?.Text);
    }

    [Fact]
    public void GivenTheCursorOnTheConflictsRow_WhenTheBannerIsBuilt_ThenOnlyTheRowNamesTheResolveKey()
    {
        AppendCommits();
        Load(Conflict("c.txt"));
        Focus(PaneKind.Graph);

        var onRow = Screen(0);
        var onCommit = Screen(1);

        Assert.Null(onRow.Banner!.Hint);
        Assert.Equal("<space>gr resolve", onCommit.Banner!.Hint!.Text);
    }

    [Fact]
    public void GivenTheKeysInTheSidebar_WhenTheGraphCursorIsOnTheRow_ThenTheBannerNamesTheResolveKey()
    {
        Load(Conflict("c.txt"));
        Focus(PaneKind.Sidebar);

        var screen = Screen(0);

        Assert.Equal("<space>gr resolve", screen.Banner!.Hint!.Text);
    }

    [Theory]
    [InlineData(80, RepositoryOperation.Rebase, false)]
    [InlineData(80, RepositoryOperation.Merge, true)]
    [InlineData(150, RepositoryOperation.Rebase, true)]
    public void GivenAnOperationWithConflicts_WhenTheYellowRowHasNoRoomForResolve_ThenTheBarNamesIt(
        int width,
        RepositoryOperation operation,
        bool rowNamesIt)
    {
        AppendCommits();
        Load(Conflict("c.txt"));
        Focus(PaneKind.Graph);
        var info = new OperationInfo(operation, "feature", 1, 2, null, null, null, null);
        Host.Dispatch(new TabCommand(_tabId, new OperationLoadedCommand(info)));
        Host.Dispatch(new ScreenResizedCommand(new ScreenExtent(width, 30), DateTimeOffset.UnixEpoch));
        _shell.Foundation.Panes.Graph.SelectedItem = 1;

        var model = _shell.Screen.Content.Model();

        var barNamesIt = model.Hints!.Any(hint => hint.Description == HintVerb.Resolve);
        Assert.Equal(!rowNamesIt, barNamesIt);
    }

    private ScreenModel Screen(int item)
    {
        var sessions = _shell.Foundation.Sessions;

        return ScreenModelFactory.Create(
            Host.Workspace,
            sessions.ActiveSession(),
            KeyMode.Normal,
            string.Empty,
            string.Empty,
            item,
            keymap: DefaultKeymap.Create());
    }

    private void AppendCommits()
    {
        var session = _shell.Foundation.Sessions.ActiveSession()!;
        var graph = CommitFactory.Graph(CommitFactory.Commit(2, "two", [1]), CommitFactory.Commit(1, "one", []));
        session.Append([graph[0], graph[1]]);
    }

    private void Focus(PaneKind pane) => Host.Dispatch(new TabCommand(_tabId, new FocusPaneCommand(pane)));

    private void Press(ActionId action) =>
        Host.Dispatch(new ActionInvoked(action, null, new InputFocus(OverlayKind.None, true)));

    private void Load(params StatusEntry[] entries) =>
        Host.Dispatch(new TabCommand(_tabId, new WorkingTreeLoadedCommand(Snapshot(entries))));

    private ShellComposition Compose()
    {
        var capabilities = new ConsoleCapabilities(IsInteractive: true, Color: ColorDepth.TrueColor, Unicode: true);
        FixedThemeConfig.Write(Path.Combine(_root, "config"), string.Empty);
        var shell = new ShellComposition(
            TestGit.Services,
            new TestPlatform(_root, capabilities),
            capabilities,
            new TuiLaunch(DriverRegistry.Names.ANSI, _root));
        new ShellWiring(shell).Connect();

        var gitDirectory = Path.Combine(_root, ".git");
        var location = new RepositoryLocation(_root, gitDirectory, gitDirectory, false, false);
        shell.Foundation.Host.Dispatch(new OpenRepositoryCommand(location));

        return shell;
    }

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
