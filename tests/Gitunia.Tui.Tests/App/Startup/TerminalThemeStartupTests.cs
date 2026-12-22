using Gitunia.Platform.Clipboard;
using Gitunia.Platform;
using Gitunia.Platform.Terminal;
using Gitunia.Tui.App.Shell;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Tests.Views.Theme;
using Gitunia.Tui.Views.Theme;
using Terminal.Gui.Drawing;
using Terminal.Gui.Drivers;
using Xunit;
using StyledSegment = Gitunia.Tui.Rendering.Styling.StyledSegment;

namespace Gitunia.Tui.Tests.App.Startup;

/// <summary>A shell with no config file, so <c>theme = auto</c>, on a terminal that answers the colour queries or not.</summary>
[Collection(PaletteScheme.Name)]
[Trait("Os", "Platform")]
public sealed class TerminalThemeStartupTests : IDisposable
{
    private static readonly StyledSegment Heading = new("x", SegmentRole.Heading);

    private readonly string _root = Directory.CreateTempSubdirectory("gitunia-theme-").FullName;

    public void Dispose()
    {
        Palette.Configure(PaletteSettings.Default);
        Directory.Delete(_root, true);
    }

    [Fact]
    public void GivenATerminalThatAnswers_WhenStarting_ThenThePaletteIsItsColours()
    {
        var colors = SamplePalettes.Get("latte");

        using var shell = Start(new TerminalColorAnswer(true, colors));

        var expected = PaletteTable.For(new PaletteSettings(ColorDepth.TrueColor, false).FollowTerminal(colors));
        Assert.Equal(colors, shell.Foundation.Config.TerminalColors);
        Assert.True(shell.Foundation.Config.Capabilities.IsLightBackground);
        Assert.Equal(
            Palette.For(Heading, false, false, expected).Foreground,
            Palette.For(Heading, false, false).Foreground);
    }

    [Fact]
    public void GivenATerminalThatDoesNotAnswer_WhenStarting_ThenThePaletteIsTheSixteenNamedColours()
    {
        using var shell = Start(null);

        Assert.Equal(new Color(ColorName16.BrightBlue), Palette.For(Heading, false, false).Foreground);
    }

    private ShellComposition Start(TerminalColorAnswer? answer)
    {
        var capabilities = new ConsoleCapabilities(IsInteractive: true, Color: ColorDepth.TrueColor, Unicode: true);

        return new ShellComposition(
            TestGit.Services,
            new AnsweringPlatform(_root, capabilities, answer),
            capabilities,
            new TuiLaunch(DriverRegistry.Names.ANSI, _root));
    }

    private sealed class AnsweringPlatform(
        string root,
        ConsoleCapabilities capabilities,
        TerminalColorAnswer? answer) : IPlatform
    {
        public string ConfigDirectory => Path.Combine(root, "config");

        public string StateDirectory => Path.Combine(root, "state");

        public ISystemClipboard Clipboard { get; } = new NoClipboard();

        public ConsoleCapabilities DetectConsole() => capabilities;

        public bool CanQueryColors(ConsoleCapabilities detected) => answer is not null;

        public TerminalColorAnswer? QueryColors(ConsoleCapabilities detected) => answer;
    }
}
