using System.Drawing;
using System.Runtime.CompilerServices;
using Gitunia.Core.Editing;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Mouse;
using Gitunia.Tui.Input;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Overlays;
using Gitunia.Tui.Rendering.Sidebar;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Views;
using Gitunia.Tui.Views.Lines;
using Terminal.Gui.Input;
using Xunit;

namespace Gitunia.Tui.Tests.Views;

// The pointer of a view on the field it draws, applied to the field the way its owner does.
[Trait("Os", "Independent")]
public sealed class FieldMouseTests
{
    private const int Width = 40;

    [Fact]
    public void GivenAPopupInput_WhenItIsClicked_ThenTheCaretGoesToTheCharacterUnderThePointer()
    {
        using var field = new FieldUnderTest("fix the graph");

        field.Click(field.ColumnOf(4));

        Assert.Equal(4, field.Value.CaretColumn);
    }

    [Fact]
    public void GivenAPopupInput_WhenItIsClickedPastTheText_ThenTheCaretGoesToTheEnd()
    {
        using var field = new FieldUnderTest("abc", caret: 0);

        field.Click(field.ColumnOf(0) + 12);

        Assert.Equal(3, field.Value.CaretColumn);
    }

    [Fact]
    public void GivenAPopupInput_WhenTheTextIsDraggedOver_ThenItIsSelectedAndTheReleaseClickKeepsIt()
    {
        using var field = new FieldUnderTest("fix the graph");
        var from = field.ColumnOf(4);
        var to = field.ColumnOf(7);

        field.Send(MouseFlags.LeftButtonPressed, from);
        field.Send(MouseFlags.LeftButtonPressed | MouseFlags.PositionReport, to);
        field.Send(MouseFlags.LeftButtonReleased, to);
        field.Click(to);

        Assert.Equal("the", field.Value.SelectedText);
    }

    [Fact]
    public void GivenADrag_WhenTheFieldStopsTakingThePointer_ThenNoMoreActionsReachIt()
    {
        using var field = new FieldUnderTest("alpha beta");
        var takes = new StrongBox<bool>(true);
        field.Takes(_ => takes.Value);
        field.Send(MouseFlags.LeftButtonPressed, field.ColumnOf(0));
        field.Send(MouseFlags.LeftButtonPressed | MouseFlags.PositionReport, field.ColumnOf(3));
        var before = field.Pointed.Count;

        takes.Value = false;
        field.Send(MouseFlags.LeftButtonPressed | MouseFlags.PositionReport, field.ColumnOf(8));

        Assert.Equal(2, before);
        Assert.Equal(before, field.Pointed.Count);
    }

    [Fact]
    public void GivenAPopupInput_WhenAWordIsDoubleClicked_ThenItIsSelected()
    {
        using var field = new FieldUnderTest("fix the graph");

        field.Send(MouseFlags.LeftButtonDoubleClicked, field.ColumnOf(9));

        Assert.Equal("graph", field.Value.SelectedText);
    }

    [Fact]
    public void GivenATextWiderThanTheBox_WhenItIsClicked_ThenTheIndexCountsTheTextScrolledAway()
    {
        using var field = new FieldUnderTest(new string('a', 100) + "xyz");

        field.Click(field.ColumnOf(101));

        Assert.Equal(101, field.Value.CaretColumn);
    }

    [Fact]
    public void GivenAWideCharacter_WhenItsSecondColumnIsClicked_ThenTheCaretGoesBeforeIt()
    {
        using var field = new FieldUnderTest("a漢b");

        field.Click(field.ColumnOf(1) + 1);

        Assert.Equal(1, field.Value.CaretColumn);
    }

    [Fact]
    public void GivenAPopupInput_WhenAnotherRowIsClicked_ThenTheViewKeepsTheClick()
    {
        using var field = new FieldUnderTest("abc");

        field.Send(MouseFlags.LeftButtonClicked, field.ColumnOf(1), row: 0);

        Assert.Empty(field.Pointed);
    }

    [Fact]
    public void GivenASidebarFilterNotBeingTyped_WhenItIsClicked_ThenThePointerSaysWhichFilterAndWhere()
    {
        var line = SidebarRowRenderer.FilterLine("main", false, Width, GraphGlyphSet.Unicode);
        var view = new LineView(new FixedLine(line))
        {
            Width = Width,
            Height = 1,
        };
        view.Layout();
        var pointed = new List<FieldPointed>();
        view.FieldMouse.Pointed += pointed.Add;

        view.NewMouseEvent(new Mouse { Flags = MouseFlags.LeftButtonClicked, Position = new Point(3, 0) });

        var only = Assert.Single(pointed);
        Assert.Equal(IdleField.Sidebar, only.Idle);
        Assert.Equal(new FieldPointer(FieldPointerKind.Place, 2), only.Action);
    }

    [Fact]
    public void GivenAFieldWithAKeyHintAfterIt_WhenTheHintIsClicked_ThenTheFieldLeavesTheClickAlone()
    {
        var glyphs = GraphGlyphSet.Unicode;
        var line = OverlayBox.Hints(
            [new HintItem("Esc", "close")],
            Width,
            glyphs,
            field: CaretField.Of("/", "abc"));
        var place = line.Field!.Value;
        var hint = line.Text.IndexOf("Esc", StringComparison.Ordinal);

        Assert.True(place.Holds(place.Column + 3));
        Assert.False(place.Holds(hint));
    }

    [Fact]
    public void GivenATextWiderThanTheBox_WhenAWordIsDoubleClicked_ThenTheSameWordStaysUnderThePointer()
    {
        using var field = new FieldUnderTest(string.Join(' ', Enumerable.Range(0, 30).Select(n => $"w{n:00}")));
        var column = field.ColumnOfShown(5);
        var before = field.Shown;

        field.Click(column);
        field.Send(MouseFlags.LeftButtonDoubleClicked, column);

        Assert.Equal(before.TrimEnd(), field.Shown.TrimEnd());
        Assert.Equal(field.Value.Text.Substring(field.Value.Selection!.Value.Start, 3), field.Value.SelectedText);
        Assert.InRange(field.Value.Selection!.Value.Start, field.FirstShown + 1, field.FirstShown + 6);
    }

    [Fact]
    public void GivenATextWiderThanTheBox_WhenADragStaysInside_ThenTheTextDoesNotScrollAndPastTheEdgeItDoesByOne()
    {
        using var field = new FieldUnderTest(new string('a', 100));
        var first = field.FirstShown;

        field.Send(MouseFlags.LeftButtonPressed, field.ColumnOfShown(20));
        field.Send(MouseFlags.LeftButtonPressed | MouseFlags.PositionReport, field.ColumnOfShown(2));
        field.Send(MouseFlags.LeftButtonPressed | MouseFlags.PositionReport, field.ColumnOfShown(3));

        Assert.Equal(first, field.FirstShown);

        field.Send(MouseFlags.LeftButtonPressed | MouseFlags.PositionReport, field.ColumnOfShown(0) - 1);

        Assert.Equal(first - 1, field.FirstShown);
    }

    [Fact]
    public void GivenATypedFieldInTheStatusBar_WhenAnOverlayHoldsAFieldOnTop_ThenTheStatusBarClickIsNotTaken()
    {
        using var fixture = new MainViewFixture(search: PromptLine.Editing("/", "abc"));
        fixture.Panes.Window.Width = Width * 2;
        fixture.Panes.Window.Height = 24;
        fixture.Panes.Window.Layout();
        var status = fixture.Panes.Window.SubViews.OfType<LineView>().Last();
        var taken = new List<FieldPointed>();
        var backdrops = 0;
        fixture.View.FieldPointed += taken.Add;
        fixture.View.Gestured += (view, _, _) => backdrops += view == DefaultMouseMap.BackdropView ? 1 : 0;
        var onField = new Mouse
        {
            Flags = MouseFlags.LeftButtonClicked,
            Position = new Point(fixture.View.FieldOnScreen()!.Value.Caret.X, 0),
        };

        status.NewMouseEvent(onField);
        var alone = taken.Count;
        var frame = new OverlayFrame(0, 0, [OverlayBox.Input(CaretField.Of("> ", "xy"), Width, GraphGlyphSet.Unicode)]);
        fixture.Panes.Overlay.Show(frame);
        fixture.Panes.Overlay.Layout();
        fixture.Gate.Set(true);
        status.NewMouseEvent(onField);
        var onPopup = new Point(frame.Lines[0].Field!.Value.Column, 0);
        fixture.Panes.Overlay.NewMouseEvent(new Mouse { Flags = MouseFlags.LeftButtonClicked, Position = onPopup });

        Assert.Equal(1, alone);
        Assert.Equal(1, backdrops);
        Assert.Equal(2, taken.Count);
        Assert.Equal(new FieldPointer(FieldPointerKind.Place, 0), taken[1].Action);
    }

    [Fact]
    public void GivenAPressBesideTheField_WhenItIsReleasedOverIt_ThenTheViewKeepsTheReleaseAndClick()
    {
        using var field = new FieldUnderTest("abc");

        field.Send(MouseFlags.LeftButtonPressed, field.ColumnOf(1), row: 0);
        field.Send(MouseFlags.LeftButtonReleased, field.ColumnOf(1));
        field.Click(field.ColumnOf(1));

        Assert.Empty(field.Pointed);
    }

    private sealed class FixedLine(StyledLine line) : ILineSource
    {
        public StyledLine Line(int width) => line;
    }

    // A popup input drawn in an overlay view, and the field its owner keeps.
    private sealed class FieldUnderTest : IDisposable
    {
        private readonly OverlayView _view = new();

        public FieldUnderTest(string text, int caret = PromptCaret.End)
        {
            Value = new TextField(text, caret);
            Show();
            _view.FieldMouse.Pointed += pointed =>
            {
                Pointed.Add(pointed);
                Value = Value.Apply(KeyEvent.Of(pointed.Action)) ?? Value;
                Show();
            };
        }

        public void Dispose() => _view.Dispose();

        public void Takes(Func<IdleField?, bool> takes) => _view.FieldMouse.Takes = takes;

        public TextField Value { get; private set; }

        public List<FieldPointed> Pointed { get; } = [];

        public int ColumnOf(int index)
        {
            var place = _view.Shown!.Lines[1].Field!.Value;

            return place.Column + TextWidth.Of(Value.Text[place.Slice.Start..index]);
        }

        public int FirstShown => Place.Slice.Start;

        public string Shown => Place.Slice.Shown;

        private FieldPlace Place => _view.Shown!.Lines[1].Field!.Value;

        public int ColumnOfShown(int offset) => Place.Column + offset;

        public void Click(int column) => Send(MouseFlags.LeftButtonClicked, column);

        public void Send(MouseFlags flags, int column, int row = 1) =>
            _view.NewMouseEvent(new Mouse { Flags = flags, Position = new Point(column, row) });

        private void Show()
        {
            var glyphs = GraphGlyphSet.Unicode;
            StyledLine[] lines =
                [OverlayBox.Title("Name", Width, glyphs), OverlayBox.Input(CaretField.Of("> ", Value), Width, glyphs)];
            _view.Show(new OverlayFrame(0, 0, lines));
            _view.Layout();
        }
    }
}
