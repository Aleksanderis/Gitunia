using Gitunia.App;
using Gitunia.Core;
using Gitunia.Core.Editing;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Mouse;
using Gitunia.Core.Shell;
using Gitunia.Tui.App;
using Gitunia.Tui.App.Shell;
using Gitunia.Tui.Input;
using Gitunia.Tui.Views;
using Terminal.Gui.ViewBase;
using Xunit;

namespace Gitunia.Tui.Tests.App.Shell;

// ux-mouse.md: a click on a filter that is shown but not being typed starts typing there, at the click.
[Trait("Os", "Independent")]
public sealed class FieldPointerControllerTests
{
    private static readonly FieldPointer Click = new(FieldPointerKind.Place, 2);

    [Theory]
    [InlineData(IdleField.Sidebar, "sidebar.filter")]
    [InlineData(IdleField.FileTree, "detail.filter")]
    public void GivenAPaneFilterNotBeingTyped_WhenItIsClicked_ThenItIsOpenedAndTheFieldGetsThePointer(
        IdleField idle,
        string action)
    {
        using var shell = new Shell();

        shell.Controller.OnPointed(new FieldPointed(Click, idle));

        Assert.Equal([action], shell.Actions);
        Assert.Equal(Click, Assert.Single(shell.Keys).FieldPointer);
    }

    [Fact]
    public void GivenTheHelpFilterNotBeingTyped_WhenItIsClicked_ThenTypingIsTakenUpAgain()
    {
        using var shell = new Shell();

        shell.Controller.OnPointed(new FieldPointed(Click, IdleField.Help));

        Assert.Equal(1, shell.HelpResumes);
        Assert.Single(shell.Keys);
    }

    [Fact]
    public void GivenAnotherFieldBeingTyped_WhenAPaneFilterIsClicked_ThenNothingHappens()
    {
        using var shell = new Shell();
        shell.Host.Dispatch(new SetKeyModeCommand(KeyMode.Insert));

        shell.Controller.OnPointed(new FieldPointed(Click, IdleField.Sidebar));

        Assert.Empty(shell.Actions);
        Assert.Empty(shell.Keys);
    }

    [Fact]
    public void GivenATypedField_WhenThePointerReachesIt_ThenNothingIsOpened()
    {
        using var shell = new Shell();

        shell.Controller.OnPointed(new FieldPointed(Click, null));

        Assert.Empty(shell.Actions);
        Assert.Equal(Click, Assert.Single(shell.Keys).FieldPointer);
    }

    private sealed class Shell : IActionRoute, ITextKeyHandler, IDisposable
    {
        private readonly View _sidebar = new();
        private readonly View _detail = new();

        public Shell()
        {
            Host = new Dispatcher(AppState.Empty);
            var keys = new KeyController(new KeymapEngine(DefaultKeymap.Create()), this, Host, textKeys: this);
            var mouse = new MouseController(DefaultMouseMap.Create(), this, new MouseGate());
            Controller = new FieldPointerController(Host, keys, mouse, () => HelpResumes++, _sidebar, _detail);
        }

        public Dispatcher Host { get; }

        public FieldPointerController Controller { get; }

        public List<string> Actions { get; } = [];

        public List<KeyEvent> Keys { get; } = [];

        public int HelpResumes { get; private set; }

        public void Route(ActionId action, int? count) => Actions.Add(action.Value);

        public bool HandleTextKey(KeyEvent key)
        {
            Keys.Add(key);

            return true;
        }

        public void Dispose()
        {
            _sidebar.Dispose();
            _detail.Dispose();
        }
    }
}
