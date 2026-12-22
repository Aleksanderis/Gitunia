using Gitunia.Core.Visual;
using Gitunia.Core.Workspaces;
using Gitunia.Git.Repositories.Models;
using Gitunia.Tui.Views;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Mouse;
using Gitunia.Core.Editing;
using Gitunia.Core.Overlays;
using Gitunia.Tui.App;
using Gitunia.App.Blame;
using Gitunia.Tui.App.Blame;
using Gitunia.Tui.Tests.App.Blame;
using Gitunia.Tui.App.Branches;
using Gitunia.Tui.App.Conflicts;
using Gitunia.Tui.App.Overlays;
using Gitunia.Tui.App.Panes;
using Gitunia.Tui.App.Pick;
using Gitunia.Tui.App.Rebase;
using Gitunia.Tui.App.FileHistory;
using Gitunia.Tui.App.Reflog;
using Gitunia.Tui.App.Settings;
using Gitunia.Tui.Input;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Tests.Fakes;
using Gitunia.Tui.Tests.Views;
using Xunit;

namespace Gitunia.Tui.Tests.App.Overlays;

[Trait("Os", "Independent")]
public sealed class GestureRouterTests : IDisposable, IActionRoute
{
    private readonly TestShell _shell = new();
    private readonly WhichKeyTimer _timer = new(TimeSpan.FromHours(1), InlineUi.Instance);
    private readonly MainViewFixture _screen = new();
    private readonly OverlayClickGuard _guard = new();
    private readonly List<ActionId> _routed = [];
    private readonly List<int?> _counts = [];
    private readonly OverlayStore _store;
    private readonly VisualRangeInput _visual;
    private readonly GestureRouter _router;
    private readonly OpenPrompt _prompt = new();

    public GestureRouterTests()
    {
        var host = _shell.Host;
        _store = new OverlayStore(host, _shell.Statuses, _timer, new TestFocusedView(() => DefaultKeymap.GraphView));
        var settings = new SettingsScreenInput(host, GraphGlyphSet.Unicode);
        var others = new OtherOverlays(
            _store,
            new ListScreens(
                new ReflogInput(host, new NoSelection(), GraphGlyphSet.Unicode),
                new BlameInput(host, new BlameStore(), new NoBlameTargets(), GraphGlyphSet.Unicode),
                new FileHistoryInput(host, GraphGlyphSet.Unicode)),
            settings,
            new PickActions(host, new NoPicks()),
            new PromptDisplays([_prompt]));
        var editors = new EditorOverlays(
            new RebaseEditorInput(host, new NoSelection(), others, GraphGlyphSet.Unicode),
            new ConflictEditorInput(host, GraphGlyphSet.Unicode),
            settings);
        var cover = new OverlayCover(_store, others, editors, host, new MouseGate());
        _visual = new VisualRangeInput(host, _screen.Panes);
        _router = new GestureRouter(
            new MouseController(DefaultMouseMap.Create(), this, new MouseGate()),
            _visual,
            new GestureServices(_guard, cover, editors, _screen.Panes));
    }

    public void Dispose()
    {
        _timer.Dispose();
        _screen.Dispose();
    }

    void IActionRoute.Route(ActionId action, int? count)
    {
        _routed.Add(action);
        _counts.Add(count);
    }

    [Fact]
    public void GivenNoOverlay_WhenDoubleClickingTheGraph_ThenItRunsTheDoubleClickAction()
    {
        _router.OnGestured(DefaultKeymap.GraphView, MouseGesture.DoubleClick, null);

        Assert.Equal([ActionIds.MenuOpenForRow], _routed);
    }

    [Fact]
    public void GivenAClickJustUsedAnOverlay_WhenDoubleClickingAPane_ThenTheGestureIsIgnored()
    {
        _guard.Mark();

        _router.OnGestured(DefaultKeymap.GraphView, MouseGesture.DoubleClick, null);

        Assert.Empty(_routed);
    }

    [Fact]
    public void GivenAnOpenConfirmDialog_WhenClickingAPaneBehindIt_ThenTheClickIsTheBackdropClickAndStartsTheDoubleClickGuard()
    {
        _shell.Confirm(new ConfirmPrompt("Delete", ["Delete branch x?"], "Cannot be undone.", "Delete"));

        _router.OnGestured(DefaultKeymap.GraphView, MouseGesture.Click, null);

        Assert.True(_guard.IsGuarding);
        Assert.Equal([ActionIds.Cancel], _routed);
    }

    [Fact]
    public void GivenAnOpenHelp_WhenScrollingTheWheelOverAPaneBehindIt_ThenTheHelpScrolls()
    {
        _store.Open(OverlayState.OpenHelp(DefaultKeymap.GraphView, KeyMode.Normal), KeyMode.Normal);

        _router.OnGestured(DefaultKeymap.GraphView, MouseGesture.WheelUp, null);

        Assert.Equal([ActionIds.ListUp], _routed);
    }

    [Fact]
    public void GivenNoOverlay_WhenScrollingTheWheelOverTheGraph_ThenItIsNotRedirected()
    {
        _router.OnGestured(DefaultKeymap.GraphView, MouseGesture.WheelUp, null);

        Assert.DoesNotContain(ActionIds.PalettePrevious, _routed);
    }

    [Theory]
    [InlineData(DefaultKeymap.SidebarView)]
    [InlineData(DefaultKeymap.WorkingMessageView)]
    public void GivenAnActiveRange_WhenStartingADragOnAViewWithoutRanges_ThenTheRangeStays(string view)
    {
        OpenTabWithRange();

        _router.OnGestured(view, MouseGesture.DragStart, null);

        Assert.True(_visual.IsActive);
    }

    [Fact]
    public void GivenAnActiveRange_WhenStartingADragOnAListPane_ThenTheOldRangeEnds()
    {
        OpenTabWithRange();

        _router.OnGestured(DefaultKeymap.GraphView, MouseGesture.DragStart, null);

        Assert.False(_visual.IsActive);
    }

    [Fact]
    public void GivenTheDirtyMarkerOfATab_WhenClickingIt_ThenTheTabIsActivatedBeforeItsWorkingTreeOpens()
    {
        _router.OnGestured(DefaultMouseMap.TabDirtyMarker, MouseGesture.Click, 2);

        Assert.Equal([ActionIds.TabNext, ActionIds.WorkingTreeOpen], _routed);
    }

    [Fact]
    public void GivenAPromptPopup_WhenScrollingTheWheelOverAPaneBehindIt_ThenThePopupHighlightMovesOneRow()
    {
        _prompt.Popup = PromptPopup.ForText("New branch", "Name", string.Empty, "create");

        _router.OnGestured(DefaultKeymap.GraphView, MouseGesture.WheelDown, null);
        _router.OnGestured(DefaultKeymap.GraphView, MouseGesture.WheelUp, null);

        Assert.Equal([ActionIds.ListDown, ActionIds.ListUp], _routed);
        Assert.Equal(
            [DefaultMouseMap.PopupWheelLines, DefaultMouseMap.PopupWheelLines],
            _counts);
    }

    [Fact]
    public void GivenAPromptPopup_WhenClickingAPaneBehindIt_ThenItCancelsLikeEsc()
    {
        _prompt.Popup = PromptPopup.ForText("New branch", "Name", string.Empty, "create");

        _router.OnGestured(DefaultKeymap.GraphView, MouseGesture.Click, null);

        Assert.Equal([ActionIds.Cancel], _routed);
    }

    [Fact]
    public void GivenAnOpenOverlay_WhenATitleRowTheBannerOrTheStatusBarIsClicked_ThenTheBackdropClickClosesIt()
    {
        _shell.Confirm(new ConfirmPrompt("Delete", ["Delete branch x?"], "Cannot be undone.", "Delete"));

        _router.OnGestured(DefaultMouseMap.BackdropView, MouseGesture.Click, null);

        Assert.Equal([ActionIds.Cancel], _routed);
    }

    private void OpenTabWithRange()
    {
        var root = Path.Combine(Path.GetTempPath(), "gitunia-gesture-router");
        var gitDirectory = Path.Combine(root, ".git");
        _shell.Host.Dispatch(new OpenRepositoryCommand(new RepositoryLocation(root, gitDirectory, gitDirectory, false, false)));
        _shell.Host.Dispatch(new VisualToggled(0, true));
        Assert.True(_visual.IsActive);
    }

    private sealed class NoSelection : IBranchSelectionSource
    {
        public BranchSelection Current() => new(null, null, null);
    }

    private sealed class NoPicks : IPickSelectionSource
    {
        public PickSelection Current() => new(null, []);

        public void EndRange()
        {
        }
    }

    private sealed class OpenPrompt : IPromptDisplay
    {
        public PromptLine StatusLine => PromptLine.Empty;

        public PromptPopup? Popup { get; set; }
    }
}
