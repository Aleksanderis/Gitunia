using Gitunia.Core.Config.Models;
using Gitunia.Core.Themes;
using Gitunia.Platform;
using Gitunia.Platform.Terminal;
using Gitunia.Tui.Rendering.Styling;
using Gitunia.Tui.Views.Theme;
using Terminal.Gui.Drawing;
using Xunit;
using StyledSegment = Gitunia.Tui.Rendering.Styling.StyledSegment;

namespace Gitunia.Tui.Tests.Views.Theme;

[Trait("Os", "Independent")]
public sealed class TerminalPaletteTests
{
    private const double ReadableRatio = 4.5;
    private const double SubtleRatio = 2.0;

    public static TheoryData<string> Names => [.. SamplePalettes.Names];

    public static TheoryData<string, ContrastLevel> NamesAndLevels
    {
        get
        {
            var cases = new TheoryData<string, ContrastLevel>();
            foreach (var name in SamplePalettes.Names)
            {
                foreach (var level in Enum.GetValues<ContrastLevel>())
                {
                    cases.Add(name, level);
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(NamesAndLevels))]
    public void GivenATerminalPalette_WhenColouringAnyRole_ThenTextReachesTheLevelsRatio(
        string name,
        ContrastLevel level)
    {
        var terminal = SamplePalettes.Get(name);
        var colors = TableOf(terminal, level);
        SegmentHighlight[] highlights = [new(false, false), new(true, true), new(true, false), new(true, true, true)];
        var failures = new List<string>();
        foreach (var role in Enum.GetValues<SegmentRole>())
        {
            foreach (var highlight in highlights)
            {
                // A cap is part of a label's fill, not text (#1561).
                if (role is SegmentRole.LaneCap || (role is SegmentRole.Border or SegmentRole.Divider && highlight.IsSelected))
                {
                    continue;
                }

                var attribute = Palette.For(new StyledSegment("x", role), highlight, colors);
                var foreground = Resolve(attribute.Foreground, terminal.Foreground);
                var ratio = Contrast(foreground, Resolve(attribute.Background, terminal.Background));
                var minimum = MinimumFor(role, level, highlight.IsSelected, foreground, colors);
                if (ratio < minimum)
                {
                    failures.Add($"{role} {highlight}: {ratio:F2} < {minimum}");
                }
            }
        }

        Assert.Empty(failures);
    }

    [Theory]
    [MemberData(nameof(NamesAndLevels))]
    public void GivenATerminalPalette_WhenColouringLanesAndTheirLabels_ThenBothReachTheLevelsRatio(
        string name,
        ContrastLevel level)
    {
        var terminal = SamplePalettes.Get(name);
        var colors = TableOf(terminal, level);
        var targets = ContrastTargets.For(level);

        for (var lane = 0; lane < colors.Lanes.Length; lane++)
        {
            var line = Palette.For(new StyledSegment("x", SegmentRole.Lane, lane), false, false, colors);
            var label = Palette.For(new StyledSegment("x", SegmentRole.LaneLabel, lane), false, false, colors);
            var drawn = ToRgb(line.Foreground);
            var lineRatio = Contrast(drawn, terminal.Background);
            var labelRatio = Contrast(ToRgb(label.Foreground), ToRgb(label.Background));

            Assert.True(lineRatio >= targets.Text, $"lane {lane}: {lineRatio:F2}");
            Assert.True(labelRatio >= ReadableRatio, $"label {lane}: {labelRatio:F2}");
        }
    }

    public static TheoryData<string, ContrastLevel?, ColorDepth> CapCases
    {
        get
        {
            var cases = new TheoryData<string, ContrastLevel?, ColorDepth>();
            foreach (var level in Enum.GetValues<ContrastLevel>())
            {
                cases.Add("ubuntu", level, ColorDepth.TrueColor);
                cases.Add("dim-dark", level, ColorDepth.TrueColor);
            }

            cases.Add("mocha", null, ColorDepth.TrueColor);
            cases.Add("mocha", null, ColorDepth.Ansi16);
            cases.Add("latte", null, ColorDepth.Ansi16);

            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(CapCases))]
    public void GivenABranchLabel_WhenDrawingItsRowInAnyState_ThenTheCapsHaveTheColourOfItsBody(
        string name,
        ContrastLevel? level,
        ColorDepth depth)
    {
        var colors = level is { } contrast
            ? TableOf(SamplePalettes.Get(name), contrast)
            : PaletteTable.For(new PaletteSettings(depth, name == "latte"));
        SegmentHighlight[] highlights =
            [new(false, false), new(true, true), new(true, false), new(true, true, true), new(true, true, true, true)];

        for (var lane = 0; lane < colors.Lanes.Length; lane++)
        {
            foreach (var highlight in highlights)
            {
                var cap = Palette.For(new StyledSegment("x", SegmentRole.LaneCap, lane), highlight, colors);
                var label = Palette.For(new StyledSegment("x", SegmentRole.LaneLabel, lane), highlight, colors);

                // Reverse video swaps the two colours on screen.
                var glyph = cap.Style.HasFlag(TextStyle.Reverse) ? cap.Background : cap.Foreground;
                var fill = label.Style.HasFlag(TextStyle.Reverse) ? label.Foreground : label.Background;
                Assert.True(glyph == fill, $"lane {lane} {highlight}: cap {glyph}, body {fill}");

                // With colours of its own the row's tint stays behind the cap.
                if (depth == ColorDepth.TrueColor)
                {
                    var row = Palette.For(new StyledSegment("x", SegmentRole.Plain), highlight, colors);
                    Assert.True(cap.Background == row.Background, $"lane {lane} {highlight}: behind the cap {cap.Background}");
                }
            }
        }
    }

    [Theory]
    [InlineData(ContrastLevel.Terminal)]
    [InlineData(ContrastLevel.Readable)]
    [InlineData(ContrastLevel.High)]
    public void GivenADimBlue_WhenColouringItsLabel_ThenTheTextIsNotTheDarkPage(ContrastLevel level)
    {
        var colors = TableOf(SamplePalettes.Get("ubuntu"), level);

        for (var lane = 0; lane < colors.Lanes.Length; lane++)
        {
            var label = Palette.For(new StyledSegment("x", SegmentRole.LaneLabel, lane), false, false, colors);
            var fill = ToRgb(label.Background);
            var best = Math.Max(Contrast(0x000000, fill), Contrast(0xffffff, fill));

            Assert.Equal(best, Contrast(ToRgb(label.Foreground), fill), 6);
        }
    }

    [Theory]
    [MemberData(nameof(NamesAndLevels))]
    public void GivenATerminalPalette_WhenColouringAChip_ThenItsTextIsTheBestOnItsOwnFill(
        string name,
        ContrastLevel level)
    {
        var colors = TableOf(SamplePalettes.Get(name), level);
        SegmentRole[] chips =
        [
            SegmentRole.StatusMode, SegmentRole.ActiveTab, SegmentRole.OverlayTitle, SegmentRole.Cursor,
            SegmentRole.JumpLabel, SegmentRole.SearchMatch, SegmentRole.StatusNoticeFresh,
            SegmentRole.StatusWarningFresh, SegmentRole.StatusErrorFresh, SegmentRole.StatusOperation,
        ];

        foreach (var role in chips)
        {
            var chip = Palette.For(new StyledSegment("x", role), false, false, colors);
            var fill = ToRgb(chip.Background);
            var best = Math.Max(Contrast(0x000000, fill), Contrast(0xffffff, fill));
            var ratio = Contrast(ToRgb(chip.Foreground), fill);

            Assert.True(ratio >= Math.Min(ReadableRatio, best), $"{role}: {ratio:F2} of {best:F2}");
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void GivenATerminalPalette_WhenAtHigh_ThenTheTintsAreNoWeakerThanAtReadable(string name)
    {
        var terminal = SamplePalettes.Get(name);
        var high = TableOf(terminal, ContrastLevel.High);
        var readable = TableOf(terminal);

        Assert.Equal(readable.SelectionFocused, high.SelectionFocused);
        Assert.Equal(readable.SelectionDim, high.SelectionDim);
        Assert.Equal(readable.RangeBackground, high.RangeBackground);
    }

    [Theory]
    [InlineData("latte")]
    [InlineData("gruvbox-dark")]
    [InlineData("xterm-dark")]
    [InlineData("dim-dark")]
    [InlineData("dim-light")]
    public void GivenColoursVisibleOnThePage_WhenAsTheTerminal_ThenNoneIsMoved(string name)
    {
        var terminal = SamplePalettes.Get(name);
        var colors = TableOf(terminal, ContrastLevel.Terminal);
        Color[] drawn = [colors.Accent, colors.Good, colors.Bad, colors.Warn, colors.Remote, colors.Info];
        int[] indexes = [4, 2, 1, 3, 5, 6];

        for (var index = 0; index < indexes.Length; index++)
        {
            var own = terminal.Ansi[indexes[index]];
            if (Contrast(own, terminal.Background) >= 2.0)
            {
                Assert.Equal(own, ToRgb(drawn[index]));
            }
        }

        Assert.Equal(Color.None, colors.BaseForeground);
    }

    [Fact]
    public void GivenAContrast_WhenResolvingTheScheme_ThenTheTableIsBuiltAtThatLevel()
    {
        var terminal = SamplePalettes.Get("dim-dark");
        var capabilities = new ConsoleCapabilities(true, ColorDepth.TrueColor, true);

        var settings = PaletteSettings.Resolve(
            capabilities,
            true,
            ThemeChoice.Auto,
            new ThemeCatalog("no-themes"),
            terminal,
            contrast: ContrastLevel.High);

        Assert.Equal(TableOf(terminal, ContrastLevel.High).Accent, PaletteTable.For(settings).Accent);
    }

    [Theory]
    [InlineData("mocha")]
    [InlineData("latte")]
    [InlineData("xterm-dark")]
    [InlineData("xterm-light")]
    [InlineData("gruvbox-dark")]
    [InlineData("solarized-dark")]
    [InlineData("solarized-light")]
    public void GivenATerminalPalette_WhenSelectingRows_ThenTheTintsStandOutInOrder(string name)
    {
        var terminal = SamplePalettes.Get(name);
        var colors = TableOf(terminal);

        var dim = Contrast(ToRgb(colors.SelectionDim), terminal.Background);
        var selected = Contrast(ToRgb(colors.SelectionFocused), terminal.Background);
        var range = Contrast(ToRgb(colors.RangeBackground), terminal.Background);

        Assert.True(dim > 1.05 && selected > dim + 0.1 && range > selected, $"{dim:F2} {selected:F2} {range:F2}");
    }

    [Fact]
    public void GivenAReadableTerminalForeground_WhenColouringPlainText_ThenPageAndTextStayTheTerminalsDefault()
    {
        var colors = TableOf(SamplePalettes.Get("mocha"));

        var plain = Palette.For(new StyledSegment("x", SegmentRole.Plain), false, false, colors);

        Assert.Equal(Color.None, plain.Foreground);
        Assert.Equal(Color.None, plain.Background);
    }

    [Fact]
    public void GivenAPaletteThatAlreadyReads_WhenBuildingTheTable_ThenItsColoursAreUsedAsTheyAre()
    {
        var terminal = SamplePalettes.Get("mocha");

        var colors = TableOf(terminal);

        Assert.Equal(terminal.Ansi[4], ToRgb(colors.Accent));
        Assert.Equal(terminal.Ansi[2], ToRgb(colors.Good));
        Assert.Equal(terminal.Ansi[1], ToRgb(colors.Bad));
    }

    [Theory]
    [InlineData("dim-dark")]
    [InlineData("dim-light")]
    public void GivenADimPalette_WhenAsTheTerminal_ThenTextAndPaletteColoursAreTheTerminalsOwn(string name)
    {
        var terminal = SamplePalettes.Get(name);

        var colors = TableOf(terminal, ContrastLevel.Terminal);

        Assert.Equal(Color.None, colors.BaseForeground);
        Assert.Equal(terminal.Ansi[4], ToRgb(colors.Accent));
        Assert.Equal(terminal.Ansi[2], ToRgb(colors.Good));
        Assert.Equal(terminal.Ansi[1], ToRgb(colors.Bad));
    }

    [Theory]
    [InlineData("dim-dark", ContrastLevel.Terminal, 2.0)]
    [InlineData("dim-light", ContrastLevel.Terminal, 2.0)]
    [InlineData("dim-dark", ContrastLevel.Readable, 4.5)]
    [InlineData("dim-light", ContrastLevel.Readable, 4.5)]
    [InlineData("dim-dark", ContrastLevel.High, 7.0)]
    [InlineData("dim-light", ContrastLevel.High, 7.0)]
    public void GivenADimPalette_WhenAtALevel_ThenTextAndAccentsReachItsRatio(
        string name,
        ContrastLevel contrast,
        double minimum)
    {
        var terminal = SamplePalettes.Get(name);
        var colors = TableOf(terminal, contrast);
        SegmentRole[] roles =
            [SegmentRole.Plain, SegmentRole.LocalBranch, SegmentRole.CurrentBranch, SegmentRole.DiffRemoved];
        foreach (var role in roles)
        {
            var attribute = Palette.For(new StyledSegment("x", role), false, false, colors);
            var ratio = Contrast(Resolve(attribute.Foreground, terminal.Foreground), terminal.Background);

            Assert.True(ratio >= minimum, $"{role}: {ratio:F2}");
        }

        Assert.True(Contrast(ToRgb(colors.Accent), terminal.Background) >= minimum, "accent");
    }

    [Theory]
    [InlineData("dim-dark")]
    [InlineData("dim-light")]
    public void GivenADimPalette_WhenRaisingTheLevel_ThenMutedTextAndAccentsOnlyGetStronger(string name)
    {
        var terminal = SamplePalettes.Get(name);
        ContrastLevel[] levels = [ContrastLevel.Terminal, ContrastLevel.Readable, ContrastLevel.High];

        var muted = levels
            .Select(level => Contrast(ToRgb(TableOf(terminal, level).Muted), terminal.Background))
            .ToList();
        var accent = levels
            .Select(level => Contrast(ToRgb(TableOf(terminal, level).Accent), terminal.Background))
            .ToList();

        Assert.True(muted[0] < muted[1] && muted[1] < muted[2], string.Join(' ', muted));
        Assert.True(accent[0] < accent[1] && accent[1] < accent[2], string.Join(' ', accent));
    }

    [Theory]
    [InlineData("dim-dark")]
    [InlineData("dim-light")]
    public void GivenADimPaletteAsTheTerminal_WhenDrawingSelectedRows_ThenTheyStandOutAndStayVisible(string name)
    {
        var terminal = SamplePalettes.Get(name);
        var colors = TableOf(terminal, ContrastLevel.Terminal);
        var page = terminal.Background;

        Assert.True(Contrast(ToRgb(colors.SelectionFocused), page) >= 1.15);
        Assert.True(Contrast(ToRgb(colors.SelectionFocused), page) > Contrast(ToRgb(colors.SelectionDim), page));
        var texts = Enum.GetValues<SegmentRole>()
            .Where(role => role is not (SegmentRole.LaneCap or SegmentRole.WhitespaceMark or SegmentRole.WhitespaceMarkAddedWord
                or SegmentRole.WhitespaceMarkRemovedWord or SegmentRole.Border or SegmentRole.Divider));
        foreach (var role in texts)
        {
            var attribute = Palette.For(new StyledSegment("x", role), true, true, colors);
            var foreground = Resolve(attribute.Foreground, terminal.Foreground);
            var ratio = Contrast(foreground, Resolve(attribute.Background, page));

            Assert.True(ratio >= 1.5, $"{role}: {ratio:F2}");
        }
    }

    [Fact]
    public void GivenAnInvisiblePaletteColour_WhenAsTheTerminal_ThenOnlyItIsMoved()
    {
        var sample = SamplePalettes.Get("dim-dark");
        var terminal = new TerminalColors(sample.Foreground, sample.Background, sample.Ansi.SetItem(4, 0x141c14));

        var colors = TableOf(terminal, ContrastLevel.Terminal);

        Assert.True(Contrast(ToRgb(colors.Accent), terminal.Background) >= 2.0);
        Assert.Equal(terminal.Ansi[2], ToRgb(colors.Good));
    }

    [Theory]
    [InlineData(ColorDepth.TrueColor)]
    [InlineData(ColorDepth.Ansi256)]
    public void GivenNoTerminalColours_WhenFollowingTheTerminal_ThenTheSixteenNamedColoursApply(ColorDepth depth)
    {
        var settings = new PaletteSettings(depth, false).FollowTerminal(null);

        Assert.Equal(ColorDepth.Ansi16, settings.Depth);
        Assert.Equal(new Color(ColorName16.BrightBlue), PaletteTable.For(settings).Accent);
    }

    [Theory]
    [InlineData(ColorDepth.None)]
    [InlineData(ColorDepth.Ansi16)]
    public void GivenFewerColours_WhenFollowingTheTerminal_ThenTheDepthAndItsSchemeStay(ColorDepth depth)
    {
        var detected = new PaletteSettings(depth, false);

        var settings = detected.FollowTerminal(SamplePalettes.Get("mocha"));

        Assert.Equal(detected, settings);
    }

    [Fact]
    public void GivenALightTerminalAndAForcedDarkTheme_WhenChoosing_ThenTheSchemePaintsItsOwnBase()
    {
        var themes = new ThemeCatalog("no-themes");

        var settings = new PaletteSettings(ColorDepth.TrueColor, false)
            .OnTerminal(SamplePalettes.Get("latte"))
            .WithTheme(new ThemeChoice(ThemeChoice.DarkName), themes);

        Assert.True(settings.PaintsBase);
        Assert.Null(settings.TerminalColors);
    }

    [Theory]
    [InlineData(ThemeChoice.AutoName, true, ColorDepth.TrueColor, true)]
    [InlineData(ThemeChoice.AutoName, false, ColorDepth.Ansi16, false)]
    [InlineData("nord", true, ColorDepth.TrueColor, false)]
    [InlineData("nord", false, ColorDepth.TrueColor, false)]
    public void GivenATheme_WhenResolvingTheScheme_ThenOnlyAutoFollowsTheTerminal(
        string theme,
        bool isAnswered,
        ColorDepth depth,
        bool usesTerminalColours)
    {
        var colors = isAnswered ? SamplePalettes.Get("latte") : null;
        var capabilities = new ConsoleCapabilities(true, ColorDepth.TrueColor, true);

        var settings = PaletteSettings.Resolve(
            capabilities,
            true,
            new ThemeChoice(theme),
            new ThemeCatalog("no-themes"),
            colors);

        Assert.Equal(depth, settings.Depth);
        Assert.Equal(usesTerminalColours, settings.TerminalColors is not null);
    }

    [Fact]
    public void GivenAKeptPage_WhenResolvingTheScheme_ThenThePreviousPageAndTextArePainted()
    {
        var terminal = SamplePalettes.Get("mocha");
        var capabilities = new ConsoleCapabilities(true, ColorDepth.TrueColor, true);
        var themes = new ThemeCatalog("no-themes");

        var settings = PaletteSettings.Resolve(capabilities, true, ThemeChoice.Auto, themes, terminal, true);
        var table = PaletteTable.For(settings);

        Assert.Equal(terminal.Background, ToRgb(table.BaseBackground));
        Assert.NotEqual(Color.None, table.BaseForeground);
    }

    private static PaletteTable TableOf(TerminalColors terminal, ContrastLevel contrast = ContrastLevel.Readable) =>
        PaletteTable.For(
            (new PaletteSettings(ColorDepth.TrueColor, false) { Contrast = contrast }).FollowTerminal(terminal));

    // Chips and labels keep at most the readable ratio; muted text, marks and lines have their own at each level.
    private static double MinimumFor(
        SegmentRole role,
        ContrastLevel level,
        bool isSelected,
        int foreground,
        PaletteTable colors)
    {
        var targets = ContrastTargets.For(level);
        if (role is SegmentRole.Border or SegmentRole.Divider)
        {
            return targets.Divider;
        }

        if (role is SegmentRole.WhitespaceMark or SegmentRole.WhitespaceMarkAddedWord
            or SegmentRole.WhitespaceMarkRemovedWord)
        {
            return Math.Min(targets.Subtle, SubtleRatio);
        }

        var minimum = Math.Min(targets.Text, ReadableRatio);
        if (level == ContrastLevel.High && !isSelected && role is SegmentRole.Plain or SegmentRole.DiffAdded
            or SegmentRole.DiffRemoved or SegmentRole.LocalBranch or SegmentRole.Heading)
        {
            minimum = targets.Text;
        }

        if (level == ContrastLevel.Terminal)
        {
            return minimum;
        }

        return isSelected && SelectionContrast.Minimum(minimum, true, foreground, colors) < minimum
            ? targets.AccentOnSelection
            : minimum;
    }

    private static int Resolve(Color color, int fallback) => color == Color.None ? fallback : ToRgb(color);

    private static int ToRgb(Color color) => (color.R << 16) | (color.G << 8) | color.B;

    private static double Contrast(int first, int second)
    {
        var lighter = Math.Max(Luminance(first), Luminance(second));
        var darker = Math.Min(Luminance(first), Luminance(second));

        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double Luminance(int rgb) =>
        (0.2126 * Linear((rgb >> 16) & 0xff)) + (0.7152 * Linear((rgb >> 8) & 0xff)) + (0.0722 * Linear(rgb & 0xff));

    private static double Linear(int channel)
    {
        var value = channel / 255.0;

        return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }
}
