using Gitunia.Core.Keymap;
using Gitunia.Core.Overlays;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Overlays;
using Xunit;

namespace Gitunia.Tui.Tests.Rendering.Overlays;

[Trait("Os", "Independent")]
public class HelpBasicsFrameTests
{
    private static readonly HelpTab Basics = HelpBasics.Build(DefaultKeymap.Create());

    [Theory]
    [InlineData(80, 24)]
    [InlineData(150, 46)]
    [InlineData(66, 25)]
    public void GivenTheBasicKeys_WhenRenderingAtCommonSizes_ThenAllRowsFitWithoutScrolling(int width, int height)
    {
        var frame = Render(width, height)!;

        var text = string.Join('\n', frame.Lines.Select(line => line.Text));
        Assert.True(frame.Lines.Count <= height - 2, $"Frame is {frame.Lines.Count} lines at {height} rows.");
        Assert.DoesNotContain("list keys scroll", text, StringComparison.Ordinal);
        Assert.Contains("j/k/↓/↑", text, StringComparison.Ordinal);
        Assert.Contains("Ctrl-hjkl/←↓↑→", text, StringComparison.Ordinal);
        Assert.DoesNotContain("also", text, StringComparison.Ordinal);
        Assert.Contains("m more keys", text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenTheBasicKeysAt80x24_WhenRendering_ThenItMatchesTheSnapshot()
    {
        var frame = Render(80, 24)!;

        Assert.Equal(
            [
                " Keys: the basics                                                               ",
                "│ Move and open                                                                │",
                "│  j/k/↓/↑        │ Move down and up                                           │",
                "│  h/l/←/→        │ Close or open a folder or section                          │",
                "│  gg/G           │ Jump to the top and the bottom                             │",
                "│  Enter          │ Open the selected item                                     │",
                "│  Esc            │ Go back, or close what is open                             │",
                "│                                                                              │",
                "│ Switch pane                                                                  │",
                "│  Tab            │ Next pane                                                  │",
                "│  Ctrl-hjkl/←↓↑→ │ The pane left, below, above or right                       │",
                "│                                                                              │",
                "│ Commands and search                                                          │",
                "│  :              │ Find and run any command by name                           │",
                "│  <space>        │ Menu of commands: press it, then follow the hints          │",
                "│  /              │ Search or filter the focused list                          │",
                "│                                                                              │",
                "│ Help and quit                                                                │",
                "│  ?              │ Show or close this help                                    │",
                "│  q              │ Quit                                                       │",
                "│ m more keys  Esc close                                                       │",
                "╰──────────────────────────────────────────────────────────────────────────────╯",
            ],
            frame.Lines.Select(line => line.Text));
    }

    [Fact]
    public void GivenTheBasicKeysOnATinyScreen_WhenRendering_ThenTheyScrollAndTheFooterSaysSo()
    {
        var frame = Render(60, 10)!;

        var text = string.Join('\n', frame.Lines.Select(line => line.Text));
        Assert.Contains("list keys scroll", text, StringComparison.Ordinal);
        Assert.True(frame.Lines.Count <= 8);
    }

    private static OverlayFrame? Render(int width, int height) =>
        HelpFrameBuilder.Build(
            [Basics],
            0,
            DefaultKeymap.GraphView,
            0,
            width,
            height,
            GraphGlyphSet.Unicode,
            "Keys: the basics",
            isBasics: true);
}
