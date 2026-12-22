using Gitunia.Platform.Clipboard;
using Gitunia.App;
using Gitunia.Core.Input;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Mouse;
using Gitunia.Core.Overlays;
using Gitunia.Core.Settings;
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
using Gitunia.Tui.Tests.Rendering.Graph;
using Gitunia.Tui.Views.Lists;
using Terminal.Gui.Drivers;
using Xunit;

namespace Gitunia.Tui.Tests.App.Startup;

/// <summary>The <c>Uncommitted changes</c> row in a composed and wired shell: key, mouse and commit actions (#1557).</summary>
[Trait("Os", "Platform")]
public sealed class UncommittedRowShellTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("gitunia-uncommitted-").FullName;
    private readonly ShellComposition _shell;
    private readonly TabId _tabId;

    private static readonly StatusEntry Untracked = new(
        StatusEntryKind.Untracked,
        "a.txt",
        null,
        FileChangeKind.Unmodified,
        FileChangeKind.Unmodified,
        null,
        ConflictKind.None,
        null);

    public UncommittedRowShellTests()
    {
        _shell = Compose(string.Empty);
        _tabId = Host.Workspace.ActiveTabId!.Value;
        LoadStatus(Untracked);
    }

    private Dispatcher Host => _shell.Foundation.Host;

    private TabViewMode Mode => Host.Workspace.ActiveTab!.View.Mode;

    public void Dispose()
    {
        _shell.Dispose();

        Directory.Delete(_root, true);
    }

    [Fact]
    public void GivenTheRow_WhenTheSettingIsTurnedOffAndOn_ThenTheRowLeavesAndReturnsAtOnce()
    {
        var session = _shell.Foundation.Sessions.ActiveSession()!;
        var graph = CommitFactory.Graph(CommitFactory.Commit(2, "two", [1]), CommitFactory.Commit(1, "one", []));
        session.Append([graph[0], graph[1]]);
        var list = _shell.Foundation.Panes.Graph;
        list.SelectedItem = 0;

        ApplyRowSetting(false);
        var hidden = (session.Source.LeadingRows, session.Source.Count, list.SelectedItem);
        ApplyRowSetting(true);

        Assert.Equal((0, 2, 0), hidden);
        Assert.Equal((1, 3), (session.Source.LeadingRows, session.Source.Count));
        Assert.Equal(1, list.SelectedItem);
    }

    [Fact]
    public void GivenTheSettingOffInTheConfig_WhenTheAppStartsOnADirtyTree_ThenThereIsNoRow()
    {
        using var restarted = Compose(""", "showUncommittedRow": false""");
        var host = restarted.Foundation.Host;

        LoadStatus(host, host.Workspace.ActiveTabId!.Value, Untracked);

        var source = Assert.IsType<GraphListSource>(restarted.Foundation.Panes.Graph.Source);
        Assert.Equal(0, source.LeadingRows);
        Assert.NotNull(UncommittedChanges.Of(host.Workspace.ActiveTab!));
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
        Assert.Equal(Core.Graph.LeadingRow.Refusal(Core.Graph.LeadingRowKind.Uncommitted), _shell.Foundation.Statuses.Log.Latest?.Text);
    }

    [Fact]
    public void GivenTheRow_WhenTheTreeBecomesClean_ThenTheRowIsGone()
    {
        LoadStatus();

        var source = Assert.IsType<GraphListSource>(_shell.Foundation.Panes.Graph.Source);
        Assert.Equal(0, source.LeadingRows);
        Assert.Equal(0, source.Count);
    }

    [Fact]
    public void GivenTheRowAboveCommits_WhenSearchAndRefJumpMoveTheCursor_ThenRowsAreCommitNumbers()
    {
        var session = _shell.Foundation.Sessions.ActiveSession()!;
        var graph = CommitFactory.Graph(CommitFactory.Commit(2, "two", [1]), CommitFactory.Commit(1, "one", []));
        session.Append([graph[0], graph[1]]);
        var view = new TerminalGraphView(_shell.Foundation);
        var list = _shell.Foundation.Panes.Graph;

        view.SelectRow(1);
        var item = list.SelectedItem;
        var row = view.SelectedRow();
        view.SelectRow(-1);

        Assert.Equal(2, item);
        Assert.Equal(1, row);
        Assert.Equal(0, list.SelectedItem);
        Assert.Equal(-1, view.SelectedRow());
    }

    [Fact]
    public void GivenAVisualRangeThatReachedTheRow_WhenVRunsAgain_ThenTheRangeEnds()
    {
        var session = _shell.Foundation.Sessions.ActiveSession()!;
        var graph = CommitFactory.Graph(CommitFactory.Commit(2, "two", [1]), CommitFactory.Commit(1, "one", []));
        session.Append([graph[0], graph[1]]);
        var list = _shell.Foundation.Panes.Graph;
        list.SelectedItem = 1;
        Press(ActionIds.VisualToggle);
        Press(ActionIds.ListUp);
        Assert.NotNull(Host.State.Shell.Visual);

        Press(ActionIds.VisualToggle);

        Assert.Equal(0, list.SelectedItem);
        Assert.Null(Host.State.Shell.Visual);
    }

    private static void LoadStatus(Dispatcher host, TabId tabId, params StatusEntry[] entries)
    {
        var branch = new StatusBranch(new HeadState(HeadKind.Branch, "main", null), null, null, null);
        var snapshot = new StatusSnapshot(branch, [.. entries], []);
        host.Dispatch(new TabCommand(tabId, new WorkingTreeLoadedCommand(snapshot)));
    }

    private ShellComposition Compose(string configOptions)
    {
        var capabilities = new ConsoleCapabilities(IsInteractive: true, Color: ColorDepth.TrueColor, Unicode: true);
        FixedThemeConfig.Write(Path.Combine(_root, "config"), configOptions);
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

    private void ApplyRowSetting(bool shows) =>
        _shell.Effects.Runner.Run(new ApplySettingsOptionsEffect(
            _shell.Foundation.Config.Options with { ShowUncommittedRow = shows }));

    private void LoadStatus(params StatusEntry[] entries) => LoadStatus(Host, _tabId, entries);

    private void Press(ActionId action) =>
        Host.Dispatch(new ActionInvoked(action, null, new InputFocus(OverlayKind.None, true)));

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
