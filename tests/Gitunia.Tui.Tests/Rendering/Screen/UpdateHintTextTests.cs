using Gitunia.Core.Updates;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Screen;
using Gitunia.Tui.Rendering.Styling;
using Xunit;

namespace Gitunia.Tui.Tests.Rendering.Screen;

[Trait("Os", "Independent")]
public class UpdateHintTextTests
{
    private static readonly UpdateNotice Notice = new("0.9.0", "gitunia update");

    [Theory]
    [InlineData(41, "Gitunia 0.9.0 available: gitunia update")]
    [InlineData(40, "Gitunia 0.9.0 available")]
    [InlineData(25, "Gitunia 0.9.0 available")]
    [InlineData(24, "")]
    [InlineData(0, "")]
    public void GivenTheRoomLeft_WhenChoosingTheText_ThenTheLongestFormThatFitsWholeWins(int room, string expected)
    {
        Assert.Equal(expected, UpdateHintText.For(Notice, room));
    }

    [Theory]
    [InlineData(120, "Gitunia 0.9.0 available: gitunia update")]
    [InlineData(70, "Gitunia 0.9.0 available")]
    [InlineData(50, "")]
    [InlineData(30, "")]
    public void GivenANotice_WhenDrawingTheStatusBar_ThenItIsWholeOnTheLeftAndHelpStaysLast(int width, string expected)
    {
        var line = ChromeBuilder.Status(Model() with { Update = Notice }, width, GraphGlyphSet.Unicode);

        Assert.Equal(width, TextWidth.Of(line.Text));
        Assert.EndsWith("? help ", line.Text, StringComparison.Ordinal);
        AssertNotice(expected, line.Text);
    }

    [Theory]
    [InlineData(100, "a message of thirty characters", "Gitunia 0.9.0 available")]
    [InlineData(80, "a message of thirty characters", "")]
    public void GivenAMessage_WhenDrawingTheStatusBar_ThenTheNoticeIsNeverCutMidway(
        int width,
        string message,
        string expected)
    {
        var model = Model() with { Update = Notice, Message = message };

        var line = ChromeBuilder.Status(model, width, GraphGlyphSet.Unicode);

        Assert.Contains(message, line.Text, StringComparison.Ordinal);
        AssertNotice(expected, line.Text);
    }

    [Fact]
    public void GivenNoNotice_WhenDrawingTheStatusBar_ThenNoHintIsDrawn()
    {
        var line = ChromeBuilder.Status(Model(), 120, GraphGlyphSet.Unicode);

        Assert.DoesNotContain("available", line.Text, StringComparison.Ordinal);
    }

    private static void AssertNotice(string expected, string line)
    {
        if (expected.Length == 0)
        {
            Assert.DoesNotContain("Gitunia", line, StringComparison.Ordinal);
            return;
        }

        Assert.Contains($"  {expected} ", line, StringComparison.Ordinal);
        Assert.DoesNotContain("…", line, StringComparison.Ordinal);
    }

    private static ScreenModel Model() =>
        new("repo", "main", 1, 1, "NORMAL", string.Empty, 1, 1, false, string.Empty);
}
