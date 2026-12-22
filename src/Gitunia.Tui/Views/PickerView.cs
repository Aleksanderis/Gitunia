using Gitunia.Core.Mouse;
using Gitunia.Core.Picker;
using Gitunia.Tui.Input;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Screen;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Views.Theme;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;

namespace Gitunia.Tui.Views;

/// <summary>The repository picker area: draws the composed picker and reports clicks on rows (a click highlights) and the gestures the mouse map decides on.</summary>
public sealed class PickerView(IScreenContent content, GraphGlyphSet glyphs) : View, IFieldCaretView
{
    private FieldOnScreen? _drawnField;
    private FieldMouse? _fieldMouse;

    /// <inheritdoc />
    public FieldMouse FieldMouse => _fieldMouse ??= new FieldMouse(FieldOn);

    /// <summary>True while something modal owns the screen: mouse input is swallowed.</summary>
    public IMouseGate Gate { get; init; } = new MouseGate();

    /// <summary>Raised with the clicked list line (a row, or a more or less line) when it is clicked (a double-click raises it before <see cref="GestureRaised"/>).</summary>
    public event Action<PickerListEntry>? RowClicked;

    /// <summary>Raised with the mouse-map view of a button (pin, remove) clicked on the highlighted row.</summary>
    public event Action<string>? ButtonClicked;

    /// <summary>Raised for a double-click on a row and for the wheel.</summary>
    public event Action<MouseGesture>? GestureRaised;

    /// <inheritdoc />
    public FieldOnScreen? Field()
    {
        var model = content.Model();
        if (model.Picker is not { } picker)
        {
            return null;
        }

        var layout = PickerLayout.Compute(picker, Viewport.Width, Viewport.Height);

        return FieldOf(Lines(model, picker), layout);
    }

    /// <inheritdoc />
    public FieldOnScreen? DrawnField() => _drawnField;

    private FieldPlace? FieldOn(int row)
    {
        var model = content.Model();
        if (model.Picker is not { } picker)
        {
            return null;
        }

        var layout = PickerLayout.Compute(picker, Viewport.Width, Viewport.Height);
        var lines = Lines(model, picker);
        var line = row - layout.BoxY;

        return line >= 0 && line < lines.Count && lines[line].Field is { } place
            ? place with { Column = layout.BoxX + place.Column }
            : null;
    }

    private static FieldOnScreen? FieldOf(IReadOnlyList<StyledLine> lines, PickerLayout layout)
    {
        for (var row = 0; row < lines.Count; row++)
        {
            if (lines[row].BarCaret is { } caret)
            {
                var point = new System.Drawing.Point(layout.BoxX + caret.Column, layout.BoxY + row);

                return new FieldOnScreen(point, caret.Selection);
            }
        }

        return null;
    }

    protected override bool OnDrawingContent(DrawContext? context)
    {
        var model = content.Model();
        if (model.Picker is not { } picker)
        {
            _drawnField = null;

            return true;
        }

        var lines = Lines(model, picker);
        var layout = PickerLayout.Compute(picker, Viewport.Width, Viewport.Height);
        _drawnField = FieldOf(lines, layout);
        for (var row = 0; row < lines.Count; row++)
        {
            LinePainter.Paint(this, lines[row], layout.BoxX, layout.BoxY + row, isFocused: true);
        }

        return true;
    }

    protected override bool OnMouseEvent(Mouse mouse)
    {
        if (!Gate.IsSuppressed && _fieldMouse?.Handle(this, mouse) == true)
        {
            return true;
        }

        if (!MouseFlagTranslator.TryTranslate(mouse.Flags, out var gesture))
        {
            return base.OnMouseEvent(mouse);
        }

        if (Gate.IsSuppressed)
        {
            return true;
        }

        if (gesture is MouseGesture.WheelUp or MouseGesture.WheelDown)
        {
            GestureRaised?.Invoke(gesture);
            return true;
        }

        if (mouse.Position is not { } position || content.Model().Picker is not { } picker)
        {
            return base.OnMouseEvent(mouse);
        }

        var layout = PickerLayout.Compute(picker, Viewport.Width, Viewport.Height);
        var line = position.Y - layout.BoxY;
        var column = position.X - layout.BoxX;
        if (!layout.IsFramed || column < 0 || column >= layout.BoxWidth)
        {
            return CompactClick(picker, layout, position.Y, gesture);
        }

        if (layout.IsFooterLine(line) && gesture is MouseGesture.Click or MouseGesture.DoubleClick)
        {
            var buttons = PickerFooterButtons.Layout(
                picker.HighlightedRow,
                layout.InnerWidth,
                picker.LocatingTabId is not null,
                content.Model().Keys,
                PickerFooterButtons.AcceptLabel(picker, layout.Visible));
            if (TitleButton.ViewAt(buttons, column - 1) is { } buttonView)
            {
                ButtonClicked?.Invoke(buttonView);
            }

            return true;
        }

        if (layout.EntryAt(line) is { } entry)
        {
            ClickRow(entry, gesture);
        }

        return true;
    }

    private bool CompactClick(PickerState picker, PickerLayout layout, int line, MouseGesture gesture)
    {
        if (!layout.IsFramed && layout.EntryAt(line) is { } entry && entry.RowIndex < picker.Rows.Length)
        {
            ClickRow(entry, gesture);
        }

        return true;
    }

    private void ClickRow(PickerListEntry entry, MouseGesture gesture)
    {
        RowClicked?.Invoke(entry);
        if (gesture == MouseGesture.DoubleClick)
        {
            GestureRaised?.Invoke(MouseGesture.DoubleClick);
        }
    }

    private IReadOnlyList<StyledLine> Lines(ScreenModel model, PickerState picker) =>
        PickerComposer.Compose(
            picker,
            model.HomeDirectory,
            Viewport.Width,
            Viewport.Height,
            glyphs,
            model.Keys,
            model.PickerBranches);
}
