using Gitunia.Platform.Terminal;
using Xunit;

namespace Gitunia.Platform.Tests;

public class TerminalColorQueryTests
{
    [Theory]
    [InlineData("\u001b]11;rgb:ffff/ffff/ffff\u001b\\", true)]
    [InlineData("\u001b]11;rgb:0000/0000/0000\u0007", false)]
    [InlineData("\u001b]11;rgb:1e1e/1e1e/2e2e\u001b\\", false)]
    [InlineData("\u001b]11;rgb:ef/f1/f5\u0007", true)]
    [InlineData("\u001b]11;rgb:f/f/f\u0007", true)]
    [InlineData("\u001b]11;rgba:ffff/ffff/ffff/ffff\u0007", true)]
    [InlineData("]11;rgb:fdf6/e3e3/c7c7\\", true)]
    public void GivenBackgroundAnswerOnly_WhenParsing_ThenLuminanceDecidesLightAndThereAreNoColours(
        string response,
        bool expected)
    {
        var answer = TerminalColorQuery.Parse(response);

        Assert.Equal(expected, answer!.IsLight);
        Assert.Null(answer.Colors);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\u001b]11;?\u001b\\")]
    [InlineData("]11;rgb:zzzz/0000/0000\\")]
    [InlineData("]11;rgb:ffff/ffff\\")]
    [InlineData("]11;rgb:fffff/ffff/ffff\\")]
    [InlineData("]11;rgb:ffff/ffff/ff")]
    [InlineData("]10;rgb:ffff/ffff/ffff\\")]
    public void GivenNoUsableBackground_WhenParsing_ThenUnknown(string response) =>
        Assert.Null(TerminalColorQuery.Parse(response));

    [Fact]
    public void GivenAllEighteenAnswers_WhenParsing_ThenEveryColourIsRead()
    {
        var palette = string.Concat(Enumerable.Range(0, 16).Select(index => $"]4;{index};rgb:{index:x2}/00/ff\\"));

        var answer = TerminalColorQuery.Parse($"]10;rgb:cdcd/d6d6/f4f4\\]11;rgb:1e1e/1e1e/2e2e\a{palette}[?64;1;2");

        var colors = answer!.Colors!;
        Assert.Equal(0xcdd6f4, colors.Foreground);
        Assert.Equal(0x1e1e2e, colors.Background);
        Assert.Equal(Enumerable.Range(0, 16).Select(index => (index << 16) | 0xff), colors.Ansi);
        Assert.False(answer.IsLight);
    }

    [Fact]
    public void GivenSeventeenAnswers_WhenParsing_ThenThereAreNoColours()
    {
        var palette = string.Concat(Enumerable.Range(0, 15).Select(index => $"]4;{index};rgb:00/00/00\\"));

        var answer = TerminalColorQuery.Parse($"]10;rgb:ffff/ffff/ffff\\]11;rgb:0000/0000/0000\\{palette}");

        Assert.Null(answer!.Colors);
    }

    [Fact]
    public void GivenTheQuery_WhenRead_ThenItAsksForForegroundBackgroundAndSixteenColours()
    {
        var query = TerminalColorSequences.Query;

        Assert.StartsWith("\u001b]10;?\u001b\\\u001b]11;?\u001b\\\u001b]4;0;?\u001b\\", query, StringComparison.Ordinal);
        Assert.EndsWith("\u001b]4;15;?\u001b\\", query, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenNotInteractive_WhenQuerying_ThenNothingIsAskedAndTheAnswerIsUnknown() =>
        Assert.Null(TerminalColorQuery.Query(false, "xterm-256color", TimeSpan.FromSeconds(5)));

    [Theory]
    [InlineData(null)]
    [InlineData("dumb")]
    [InlineData("linux")]
    public void GivenTerminalWithoutOsc_WhenQuerying_ThenUnknown(string? term) =>
        Assert.Null(TerminalColorQuery.Query(true, term, TimeSpan.FromSeconds(5)));

    [Fact]
    public void GivenNoColor_WhenQueryingThroughThePlatform_ThenNothingCanBeAsked()
    {
        var capabilities = new ConsoleCapabilities(true, ColorDepth.None, true);
        var platform = new TerminalPlatform(_ => "xterm");

        Assert.False(platform.CanQueryColors(capabilities));
        Assert.Null(platform.QueryColors(capabilities));
    }
}
