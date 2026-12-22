using System.Drawing;
using Gitunia.Git.Commits.Models;
using Gitunia.Git.Conflicts.Models;
using Gitunia.Core.Conflicts;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Git.Conflicts;
using Gitunia.Git.Refs.Models;
using Gitunia.Git.Status.Models;
using Gitunia.App;
using Gitunia.Platform.Clipboard;
using Gitunia.Core.Editing;
using Gitunia.Core.Input;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Overlays;
using Gitunia.Core.Workspaces;
using Gitunia.Git.Repositories.Models;
using Gitunia.Platform;
using Gitunia.Platform.Terminal;
using Gitunia.Tui.App.Clipboard;
using Gitunia.Tui.App.Shell;
using Terminal.Gui.Drivers;
using Terminal.Gui.Input;
using Xunit;

namespace Gitunia.Tui.Tests.App.Startup;

/// <summary>The editors' keys in a composed and wired shell (#1593).</summary>
[Trait("Os", "Platform")]
public sealed class EditorShellTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("gitunia-editor-").FullName;
    private readonly ShellComposition _shell;

    public EditorShellTests()
    {
        var capabilities = new ConsoleCapabilities(IsInteractive: true, Color: ColorDepth.TrueColor, Unicode: true);
        FixedThemeConfig.Write(Path.Combine(_root, "config"), string.Empty);
        _shell = new ShellComposition(
            TestGit.Services,
            new TestPlatform(_root, capabilities),
            capabilities,
            new TuiLaunch(DriverRegistry.Names.ANSI, _root));
        new ShellWiring(_shell).Connect();
        var gitDirectory = Path.Combine(_root, ".git");
        var location = new RepositoryLocation(_root, gitDirectory, gitDirectory, false, false);
        _shell.Foundation.Host.Dispatch(new OpenRepositoryCommand(location));
    }

    private Dispatcher Host => _shell.Foundation.Host;

    public void Dispose()
    {
        _shell.Dispose();

        Directory.Delete(_root, true);
    }

    [Fact]
    public void GivenTheMessageBoxBeingTyped_WhenCtrlCArrivesWithoutASelection_ThenItIsTheEditorsKeyAndDoesNotQuit()
    {
        Press(ActionIds.WorkingTreeOpen);
        Press(ActionIds.WorkingTreeWriteMessage);

        _shell.Keys.Input.OnKeyDown(null, Key.C.WithCtrl);

        Assert.True(_shell.Keys.TextEditors.TakesCtrlC);
        Assert.Equal(TextEditing.NothingSelectedNotice, _shell.Foundation.Statuses.Log.Latest?.Text);
    }

    [Fact]
    public void GivenSelectedTextInTheMessageBox_WhenCtrlXArrives_ThenItIsCutAndKeptForThePaste()
    {
        Press(ActionIds.WorkingTreeOpen);
        Press(ActionIds.WorkingTreeWriteMessage);
        _shell.Keys.Input.OnKeyDown(null, Key.A);
        _shell.Keys.Input.OnKeyDown(null, Key.B);
        _shell.Keys.Input.OnKeyDown(null, Key.CursorLeft.WithShift);

        _shell.Keys.Input.OnKeyDown(null, Key.X.WithCtrl);

        Assert.Equal("a", Host.Workspace.ActiveTab!.Commit.Draft!.Editor.Text);
        Assert.Equal("b", _shell.Foundation.Clipboard.LastCopied);
    }

    [Fact]
    public void GivenTheDefaultCommandLevel_WhenTheConflictActionsMenuIsOpened_ThenItListsTheAdvancedCommandsToo()
    {
        OpenConflictEditor();

        _shell.Foundation.Panes.Window.Frame = new Rectangle(0, 0, 150, 46);
        _shell.Foundation.Panes.Window.Layout();

        _shell.Keys.Overlays.Handle(ActionIds.MenuOpenForRow, null);

        var listed = _shell.Overlays.Store.State.Palette!.Entries.Select(entry => entry.Action).ToList();
        Assert.Contains(ActionIds.ConflictEditorRedo, listed);
        Assert.Contains(ActionIds.ConflictEditorRecreate, listed);
    }

    [Fact]
    public void GivenSelectedTextInThePaletteFilter_WhenCtrlXArrives_ThenTheFieldCutsIt()
    {
        var fields = new FieldClipboard(
            _shell.Screen.View,
            _shell.Foundation.Clipboard,
            _shell.Foundation.Paster,
            _shell.Keys.Keys,
            _shell.Overlays.KeyFocus);
        // A field is on screen only once the views have a size.
        _shell.Foundation.Panes.Window.Frame = new Rectangle(0, 0, 150, 46);
        _shell.Foundation.Panes.Window.Layout();
        _shell.Keys.Input.OnKeyDown(null, new Key(':'));
        _shell.Keys.Input.OnKeyDown(null, Key.A);
        _shell.Keys.Input.OnKeyDown(null, Key.B);
        _shell.Keys.Input.OnKeyDown(null, Key.CursorLeft.WithShift);

        var isTaken = fields.TryHandle(Key.X.WithCtrl);

        Assert.True(isTaken);
        Assert.Equal("b", _shell.Foundation.Clipboard.LastCopied);
        Assert.Equal("a", _shell.Overlays.Store.State.Palette?.Query);
        Assert.False(fields.TryHandle(Key.C.WithCtrl));
    }

    private void OpenConflictEditor()
    {
        var tabId = Host.Workspace.ActiveTabId!.Value;
        var head = new HeadState(HeadKind.Branch, "main", null);
        var entry = new StatusEntry(
            StatusEntryKind.Unmerged,
            "a.txt",
            null,
            FileChangeKind.Unmodified,
            FileChangeKind.Modified,
            null,
            ConflictKind.BothModified,
            null);
        var snapshot = new StatusSnapshot(new StatusBranch(head, null, null, null), [entry], []);
        Host.Dispatch(new TabCommand(tabId, new WorkingTreeLoadedCommand(snapshot)));
        Host.Dispatch(new TabCommand(tabId, new FocusPaneCommand(PaneKind.WorkingUnstaged)));
        Host.Dispatch(new TabCommand(tabId, new SelectWorkingTreeFileCommand(WorkingTreeSection.Unstaged, 0)));
        Host.Dispatch(new ConflictOpenRequested(true, new ConflictViewport(10, 6)));
        var parts = ConflictParser.Parse("<<<<<<< HEAD\na\n=======\nb\n>>>>>>> side\n").Parts!;
        Host.Dispatch(new ConflictFileRead(
            tabId,
            Host.State.Shell.Conflict.Generation,
            "a.txt",
            ConflictKind.BothModified,
            ConflictReadResult.OfText(parts)));
    }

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
