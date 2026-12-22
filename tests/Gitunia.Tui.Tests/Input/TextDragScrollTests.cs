using Gitunia.Core.Editing;
using Gitunia.Tui.Input;
using Gitunia.Tui.Input.Editing;
using Xunit;

namespace Gitunia.Tui.Tests.Input;

[Trait("Os", "Independent")]
public class TextDragScrollTests
{
    private readonly ManualDelay _delay = new();
    private readonly DraggedEditor _editor = new();

    [Fact]
    public void GivenAPointerRestingPastTheText_WhenTheDelayPasses_ThenTheDragGoesOnUntilTheTextEnds()
    {
        var scroll = new TextDragScroll(_delay);
        _editor.LinesLeft = 2;

        scroll.Follow(_editor);
        while (_delay.Pending.TryDequeue(out var step))
        {
            step();
        }

        Assert.Equal(3, _editor.Steps);
    }

    [Fact]
    public void GivenARunningDrag_WhenTheButtonIsReleased_ThenTheEditorEndsItAndNothingScrolls()
    {
        var scroll = new TextDragScroll(_delay);
        _editor.LinesLeft = 2;
        scroll.Follow(_editor);

        scroll.Stop();
        _delay.Pending.Dequeue()();

        Assert.True(_editor.IsEnded);
        Assert.Equal(0, _editor.Steps);
    }

    private sealed class ManualDelay : IUiDelay
    {
        public Queue<Action> Pending { get; } = new();

        public void RunAfter(TimeSpan delay, Action work) => Pending.Enqueue(work);
    }

    private sealed class DraggedEditor : ITextEditorHost
    {
        public int LinesLeft { get; set; }

        public int Steps { get; private set; }

        public bool IsEnded { get; private set; }

        public bool IsTyping => true;

        public void Send(TextEditorEvent input)
        {
        }

        public CaretPlace? Caret() => null;

        public bool ContinueDrag()
        {
            Steps++;

            return LinesLeft-- > 0;
        }

        public void EndDrag() => IsEnded = true;
    }
}
