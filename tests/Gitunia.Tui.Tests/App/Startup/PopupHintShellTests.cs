using System.Drawing;
using Gitunia.App;
using Gitunia.Core.Config.Models;
using Gitunia.Core.Reflog;
using Gitunia.Core.Settings;
using Gitunia.Core.Settings.Models;
using Gitunia.Git.Reflog.Models;
using Gitunia.Tui.Tests.Rendering.Graph;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Shell;
using Gitunia.Core.Workspaces;
using Gitunia.Git.Repositories.Models;
using Gitunia.Platform;
using Gitunia.Platform.Clipboard;
using Gitunia.Platform.Terminal;
using Gitunia.Tui.App.Shell;
using Terminal.Gui.Drivers;
using Xunit;

namespace Gitunia.Tui.Tests.App.Startup;

/// <summary>
/// The status bar repeats no key of an open popup, screen or dialog, in a composed and wired shell (#1599).
/// </summary>
[Trait("Os", "Platform")]
public sealed class PopupHintShellTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("gitunia-popup-hints-").FullName;
    private readonly ShellComposition _shell;

    public PopupHintShellTests()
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
        Host.Dispatch(new OpenRepositoryCommand(location));
    }

    private Dispatcher Host => _shell.Foundation.Host;

    public void Dispose()
    {
        _shell.Dispose();

        Directory.Delete(_root, true);
    }

    [Theory]
    [InlineData("help.show", 150, 46)]
    [InlineData("help.show", 80, 24)]
    [InlineData("status.history", 150, 46)]
    [InlineData("status.history", 80, 24)]
    [InlineData("palette.open", 150, 46)]
    [InlineData("palette.open", 80, 24)]
    [InlineData("settings.open", 150, 46)]
    [InlineData("settings.open", 80, 24)]
    [InlineData("reflog.open", 150, 46)]
    [InlineData("reflog.open", 80, 24)]
    public void GivenAPopupWithItsOwnKeys_WhenItOpens_ThenTheBarHasNoHint(string action, int width, int height)
    {
        Resize(width, height);
        Assert.NotEmpty(_shell.Screen.Content.Model().Hints!);

        _shell.Route.ActionInput.Route(new ActionId(action), null);
        FinishReading(action);

        Assert.True(_shell.Screen.Frames.ShownListsKeys);
        Assert.Empty(_shell.Screen.Content.Model().Hints!);

        // Another theme here would reach the palette of every test drawing in parallel (#1601).
        Assert.Equal(ThemeChoice.Dark, _shell.Foundation.Config.Theme);
    }

    [Theory]
    [InlineData(150, 46)]
    [InlineData(80, 24)]
    public void GivenTheActionsMenuWithoutAFooter_WhenItOpens_ThenTheBarKeepsItsHints(int width, int height)
    {
        var graph = CommitFactory.Graph(CommitFactory.Commit(2, "two", [1]), CommitFactory.Commit(1, "one", []));
        _shell.Foundation.Sessions.ActiveSession()!.Append([graph[0], graph[1]]);
        Resize(width, height);
        _shell.Foundation.Panes.Graph.SelectedItem = 0;

        _shell.Route.ActionInput.Route(ActionIds.MenuOpenForRow, null);

        Assert.NotNull(_shell.Overlays.Store.State.Palette);
        Assert.False(_shell.Screen.Frames.ShownListsKeys);
        Assert.NotEmpty(_shell.Screen.Content.Model().Hints!);
    }

    [Fact]
    public void GivenAPopupIsOpen_WhenItCloses_ThenTheBarHasItsHintsAgain()
    {
        Resize(150, 46);
        _shell.Route.ActionInput.Route(ActionIds.HelpShow, null);

        _shell.Route.ActionInput.Route(ActionIds.Cancel, null);

        Assert.False(_shell.Screen.Frames.ShownListsKeys);
        Assert.NotEmpty(_shell.Screen.Content.Model().Hints!);
    }

    // The settings file and the reflog are read on a worker thread; the test hands the results over itself.
    private void FinishReading(string action)
    {
        if (action == ActionIds.SettingsOpen.Value)
        {
            var snapshot = new ConfigSnapshot(true, FixedThemeConfig.Content(), "hash");
            var read = new SettingsRead(snapshot, SettingsValueReader.Read(snapshot, _root, _ => true));
            Host.Dispatch(new SettingsFileRead(SettingsReadIntent.Open, read, [.. SettingsRegistry.All], []));
        }
        else if (action == ActionIds.ReflogOpen.Value)
        {
            var entry = new ReflogEntry(0, new string('a', 40), "commit", "message", DateTimeOffset.UnixEpoch);
            var tabId = Host.Workspace.ActiveTabId!.Value;
            var generation = Host.State.Shell.Reflog.Generation;
            Host.Dispatch(new ReflogLoaded(tabId, generation, "HEAD", "HEAD", false, [entry]));
        }
    }

    private void Resize(int width, int height)
    {
        _shell.Foundation.Panes.Window.Frame = new Rectangle(0, 0, width, height);
        _shell.Foundation.Panes.Window.Layout();
        Host.Dispatch(new ScreenResizedCommand(new ScreenExtent(width, height), DateTimeOffset.UnixEpoch));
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
