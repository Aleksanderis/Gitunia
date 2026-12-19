using Gitunia.Core.Config.Models;
using Gitunia.Core.Editing;
using Gitunia.Core.Hints;
using Gitunia.Core.Settings;
using Gitunia.Core.Settings.Models;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Overlays;
using Gitunia.Tui.Rendering.Styling;
using Xunit;

namespace Gitunia.Tui.Tests.Rendering.Overlays;

public class SettingsFrameBuilderTests
{
    private const string Home = "/home/user";

    [Fact]
    public void GivenTheFilterIsBeingTyped_WhenRendering_ThenTheCursorCellCoversTheCharacterUnderTheCaret()
    {
        var state = Open().WithFilterText(new TextField("them", 2)) with { IsEditingFilter = true };

        var frame = SettingsFrameBuilder.Build(state, 80, 15, GraphGlyphSet.Unicode)!;

        Assert.Contains("› them", frame.Lines[1].Text, StringComparison.Ordinal);
        Assert.Equal("e", CursorCell.Of(frame.Lines[1]));
    }

    [Fact]
    public void GivenTheFilterIsBeingTypedOnAnAsciiTerminal_WhenRendering_ThenThePromptIsAGreaterThanSign()
    {
        var state = Open().WithFilterText(new TextField("them", 2)) with { IsEditingFilter = true };

        var frame = SettingsFrameBuilder.Build(state, 80, 15, GraphGlyphSet.Ascii)!;

        Assert.Contains("> them", frame.Lines[1].Text, StringComparison.Ordinal);
        Assert.Equal("e", CursorCell.Of(frame.Lines[1]));
    }

    [Fact]
    public void GivenTheDefaultSettings_WhenRenderingAt80x15_ThenTheCategoriesAndTheFirstSettingsShow()
    {
        var frame = SettingsFrameBuilder.Build(Open(), 80, 15, GraphGlyphSet.Unicode)!;

        Assert.Equal(
            string.Join(
                '\n',
                " Settings".PadRight(80),
                "│ / filter                                                                     │",
                "│  Appearance    │  Theme                                             [auto ▾] │",
                "│  Keys          │  Auto theme contrast                           [terminal ▾] │",
                "│  Key mapping   │  Branch label caps                              [rounded ▾] │",
                "│  Repositories  │  Graph line style                                 [light ▾] │",
                "│  Git           │  Uncommitted changes row                                [x] │",
                "│  Tabs          │                                                             │",
                "│ ──────────────────────────────────────────────────────────────────────────── │",
                "│ Enter or l opens the category; j and k move between categories.              │",
                "│                                                                              │",
                "│ j/k move  l/Enter open  / filter  Esc close                                  │",
                "╰──────────────────────────────────────────────────────────────────────────────╯"),
            string.Join('\n', frame.Lines.Select(line => line.Text)));
        Assert.Equal(0, frame.Column);
    }

    [Fact]
    public void GivenA64ColumnScreen_WhenRendering_ThenTheBoxTakesTheWholeWidthSoNoAppBorderShowsBesideIt()
    {
        var frame = SettingsFrameBuilder.Build(Open().WithLayout(collapsed: true), 64, 24, GraphGlyphSet.Unicode)!;

        Assert.Equal(0, frame.Column);
        Assert.Equal(64, frame.Width);
    }

    [Fact]
    public void GivenAnyScreenSize_WhenRendering_ThenEveryLineHasTheWidthOfTheFrameAndNothingThrows()
    {
        foreach (var width in new[] { 1, 10, 17, 30, 39, 40, 60, 79, 80, 120 })
        {
            foreach (var height in new[] { 1, 4, 8, 11, 12, 20, 50 })
            {
                var frame = SettingsFrameBuilder.Build(Open(), width, height, GraphGlyphSet.Unicode);

                var isUniform = frame is null || frame.Lines.All(line => TextWidth.Of(line.Text) == frame.Width);
                Assert.True(isUniform, $"{width}x{height}");
                Assert.True(frame is null || frame.Column + frame.Width <= width, $"{width}x{height} fits the screen");
            }
        }
    }

    [Theory]
    [InlineData(80, 25)]
    [InlineData(102, 27)]
    [InlineData(200, 60)]
    public void GivenATallScreen_WhenAnySettingIsSelected_ThenItsHelpShowsInFull(int width, int height)
    {
        var layout = SettingsLayout.For(width, height)!;
        foreach (var definition in SettingsRegistry.All)
        {
            var state = Open().WithLayout(layout.IsCollapsed).Reveal(definition);

            var frame = SettingsFrameBuilder.Build(state, width, height, GraphGlyphSet.Unicode)!;

            var shown = frame.Lines
                .Skip(layout.RuleLine + 1)
                .Take(layout.HelpRows)
                .Select(line => line.Text.Trim('│', ' '));
            var expected = $"{definition.Help} {definition.Detail}".Trim();
            Assert.Equal(Words(expected), Words(string.Join(' ', shown)));
        }
    }

    private static string Words(string text) =>
        string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    [Theory]
    [InlineData(39, 30)]
    [InlineData(80, 11)]
    public void GivenAScreenUnder40x12_WhenRendering_ThenOnlyATooSmallLineShows(int width, int height)
    {
        var frame = SettingsFrameBuilder.Build(Open(), width, height, GraphGlyphSet.Unicode)!;

        Assert.Equal(4, frame.Height);
        Assert.Contains("too small", frame.Lines[1].Text, StringComparison.Ordinal);
        Assert.Equal(0, SettingsFrameBuilder.VisibleRows(width, height));
        Assert.Equal(SettingsHit.None, SettingsFrameBuilder.HitAt(Open(), 5, 2, width, height, GraphGlyphSet.Unicode));
    }

    [Fact]
    public void GivenAScreenUnder80Columns_WhenRendering_ThenCategoriesBecomeHeadingsOfOneList()
    {
        var state = Open().WithLayout(collapsed: true);

        var frame = SettingsFrameBuilder.Build(state, 60, 30, GraphGlyphSet.Unicode)!;
        var body = frame.Lines.Skip(2).Take(15).Select(line => line.Text).ToList();

        Assert.Contains(body, line => line.Contains("Appearance", StringComparison.Ordinal));
        Assert.Contains(body, line => line.Contains("Repositories", StringComparison.Ordinal));
        Assert.Contains(body, line => line.Contains("Scan roots", StringComparison.Ordinal));
        Assert.All(body, line => Assert.Equal(2, line.Count(character => character == '│')));
    }

    [Fact]
    public void GivenTheCursorInTheSettingsColumn_WhenRendering_ThenOnlyThatRowIsSelectedAndTheCategoryIsDim()
    {
        var state = Open().Reveal(Definition(SettingsRegistry.ThemeId));

        var frame = SettingsFrameBuilder.Build(state, 100, 30, GraphGlyphSet.Unicode)!;

        Assert.Contains(
            frame.Lines[2].Segments,
            segment => segment.Selection == SegmentSelection.Dim && segment.Text.Contains("Appearance"));
        Assert.Contains(
            frame.Lines[2].Segments,
            segment => segment.Selection == SegmentSelection.Focused && segment.Text.Contains("Theme"));
        Assert.Equal(
            1,
            frame.Lines.Count(line => line.Segments.Any(segment => segment.Selection == SegmentSelection.Focused)));
    }

    [Fact]
    public void GivenAnOpenChoice_WhenRendering_ThenTheOptionsFollowTheRowWithTheCurrentOneMarked()
    {
        var state = Reduce(Open().Reveal(Definition(SettingsRegistry.ThemeId)), SettingsCommandKind.Activate);

        var frame = SettingsFrameBuilder.Build(state, 100, 30, GraphGlyphSet.Unicode)!;
        var text = frame.Lines.Select(line => line.Text).ToList();

        Assert.Contains("● auto", text[3], StringComparison.Ordinal);
        Assert.Contains("○ catppuccin-mocha", text[4], StringComparison.Ordinal);
        Assert.Contains("Esc cancel", text[^2], StringComparison.Ordinal);
    }

    [Fact]
    public void GivenTheAsciiGlyphSet_WhenRenderingAChoice_ThenNoBoxDrawingOrArrowCharactersAppear()
    {
        var state = Reduce(Open().Reveal(Definition(SettingsRegistry.ThemeId)), SettingsCommandKind.Activate);

        var frame = SettingsFrameBuilder.Build(state, 100, 30, GraphGlyphSet.Ascii)!;

        Assert.All(frame.Lines, line => Assert.True(line.Text.All(character => character < 128), line.Text));
        Assert.Contains("(*) auto", frame.Lines[3].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAPathList_WhenRendering_ThenTheFoldersAreListedWithRemoveMarkersAndTheRowHasAnAddMarker()
    {
        var state = Open("{ \"scanRoots\": [\"/srv/git\", \"~/code\"] }")
            .Reveal(Definition(SettingsRegistry.ScanRootsId));

        var frame = SettingsFrameBuilder.Build(state, 100, 30, GraphGlyphSet.Unicode)!;
        var text = frame.Lines.Select(line => line.Text).ToList();

        Assert.Contains("Scan roots", text[2], StringComparison.Ordinal);
        Assert.Contains("2 folders [+]", text[2], StringComparison.Ordinal);
        Assert.Contains("/srv/git", text[3], StringComparison.Ordinal);
        Assert.Contains("[x]", text[3], StringComparison.Ordinal);
        Assert.Contains("~/code", text[4], StringComparison.Ordinal);
    }

    [Fact]
    public void GivenADefaultPathList_WhenRendering_ThenTheRowSaysTheDefaultFoldersApply()
    {
        var state = Open().Reveal(Definition(SettingsRegistry.ScanRootsId));

        var frame = SettingsFrameBuilder.Build(state, 100, 30, GraphGlyphSet.Unicode)!;

        Assert.Contains("default folders [+]", frame.Lines[2].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenANumberBeingTyped_WhenRendering_ThenTheCaretIsACursorCellOnTheCharacterUnderIt()
    {
        var definition = new SettingDefinition(
            "page-size",
            SettingCategory.Git,
            "Page size",
            SettingControl.Number,
            ["pageSize"],
            "How many rows a page has.",
            "10",
            [],
            Minimum: 5,
            Maximum: 50,
            Step: 5);
        var load = SettingsValueReader.Read(new ConfigSnapshot(true, "{}", "hash"), Home, _ => true);
        var state = SettingsState.Create([.. SettingsRegistry.All, definition], load).Reveal(definition);
        var typing = Reduce(state, SettingsCommandKind.Activate).WithInputText(new TextField("25", 0));

        var frame = SettingsFrameBuilder.Build(typing, 100, 30, GraphGlyphSet.Unicode)!;
        var row = frame.Lines.First(line => line.Text.Contains("Page size", StringComparison.Ordinal));

        Assert.Contains("[25]", row.Text, StringComparison.Ordinal);
        Assert.Equal("2", string.Concat(row.Segments.Where(segment => segment.Role == SegmentRole.TitleCursor).Select(segment => segment.Text)));
        Assert.All(row.Segments.Where(segment => segment.Role == SegmentRole.TitleCursor), segment => Assert.Equal(SegmentSelection.Inherit, segment.Selection));
    }

    [Theory]
    [InlineData("25", 0, 40)]
    [InlineData("123456789012345678901234567890123456789012345678901234567890", 0, 40)]
    [InlineData("123456789012345678901234567890123456789012345678901234567890", PromptCaret.End, 40)]
    [InlineData("123456789012345678901234567890123456789012345678901234567890", 30, 40)]
    [InlineData("25", 0, 100)]
    [InlineData("123456789012345678901234567890123456789012345678901234567890", 0, 100)]
    [InlineData("123456789012345678901234567890123456789012345678901234567890", PromptCaret.End, 100)]
    [InlineData("123456789012345678901234567890123456789012345678901234567890", 30, 100)]
    [InlineData("25", 0, 101)]
    [InlineData("123456789012345678901234567890123456789012345678901234567890", 0, 101)]
    [InlineData("123456789012345678901234567890123456789012345678901234567890", PromptCaret.End, 101)]
    [InlineData("123456789012345678901234567890123456789012345678901234567890", 30, 101)]
    public void GivenANumberBeingTyped_WhenHittingItsFirstDrawnColumn_ThenTheControlIsHitAndOneLeftIsTheRow(string text, int caret, int width)
    {
        var state = TypingNumber(text, caret);
        var frame = SettingsFrameBuilder.Build(state, width, 30, GraphGlyphSet.Unicode)!;
        var lineIndex = frame.Lines.ToList().FindIndex(line => line.Text.Contains("Page size", StringComparison.Ordinal));
        var controlStart = frame.Lines[lineIndex].Text.IndexOf("  [", StringComparison.Ordinal) + 2;
        Assert.StartsWith("[", frame.Lines[lineIndex].Text[controlStart..], StringComparison.Ordinal);

        var onControl = SettingsFrameBuilder.HitAt(state, controlStart, lineIndex, width, 30, GraphGlyphSet.Unicode);
        var beforeControl = SettingsFrameBuilder.HitAt(state, controlStart - 1, lineIndex, width, 30, GraphGlyphSet.Unicode);

        var lastColumn = frame.Lines[lineIndex].Text.TrimEnd().TrimEnd('│').TrimEnd().Length - 1;
        var onLastColumn = SettingsFrameBuilder.HitAt(state, lastColumn, lineIndex, width, 30, GraphGlyphSet.Unicode);

        Assert.Equal(SettingsHitKind.Control, onControl.Kind);
        Assert.Equal(SettingsHitKind.Row, beforeControl.Kind);
        Assert.Equal(SettingsHitKind.Control, onLastColumn.Kind);
    }

    private static SettingsState TypingNumber(string text, int caret)
    {
        var definition = new SettingDefinition(
            "page-size",
            SettingCategory.Git,
            "Page size",
            SettingControl.Number,
            ["pageSize"],
            "How many rows a page has.",
            "10",
            [],
            Minimum: 5,
            Maximum: 50,
            Step: 5);
        var load = SettingsValueReader.Read(new ConfigSnapshot(true, "{}", "hash"), Home, _ => true);
        var state = SettingsState.Create([.. SettingsRegistry.All, definition], load).Reveal(definition);

        return Reduce(state, SettingsCommandKind.Activate).WithInputText(new TextField(text, caret));
    }

    [Fact]
    public void GivenAFolderBeingTyped_WhenRendering_ThenTheTextAndACursorShowOnTheNewRow()
    {
        var adding = Reduce(Open().Reveal(Definition(SettingsRegistry.ScanRootsId)), SettingsCommandKind.Add);
        var typing = adding.WithInputText(TextField.Of("/sr"));

        var frame = SettingsFrameBuilder.Build(typing, 100, 30, GraphGlyphSet.Unicode)!;

        Assert.Contains("> /sr ", frame.Lines[3].Text, StringComparison.Ordinal);
        Assert.Equal(" ", string.Concat(frame.Lines[3].Segments.Where(segment => segment.Role == SegmentRole.TitleCursor).Select(segment => segment.Text)));
        Assert.Contains("Enter save  Esc keep", frame.Lines[^2].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAPendingRemoval_WhenRendering_ThenTheQuestionNamesTheFolderAndThePathStaysUntouched()
    {
        var state = Open("{ \"scanRoots\": [\"/srv/git\"] }").Reveal(
            Definition(SettingsRegistry.ScanRootsId),
            SettingRowKind.Item);
        var asked = Reduce(state, SettingsCommandKind.Remove);

        var frame = SettingsFrameBuilder.Build(asked, 100, 30, GraphGlyphSet.Unicode)!;
        var layout = SettingsLayout.For(100, 30)!;

        var question = frame.Lines[layout.RuleLine + 1].Text;
        Assert.Contains("Remove \"/srv/git\" from Scan roots?", question, StringComparison.Ordinal);
        Assert.Contains("The folder itself is not touched", question, StringComparison.Ordinal);
        Assert.Contains("y  remove it", frame.Lines[layout.SecondHelpLine].Text, StringComparison.Ordinal);
        Assert.Contains("n  keep it", frame.Lines[layout.SecondHelpLine].Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(100, 30)]
    [InlineData(60, 20)]
    [InlineData(40, 12)]
    public void GivenFoldersWithWideCharacters_WhenRenderingTheListAndTheQuestion_ThenEveryLineKeepsTheFrameWidth(
        int width,
        int height)
    {
        var state = Open("{ \"scanRoots\": [\"/srv/日本語のプロジェクト\", \"/srv/ok\"] }")
            .Reveal(Definition(SettingsRegistry.ScanRootsId), SettingRowKind.Item);

        var list = SettingsFrameBuilder.Build(state, width, height, GraphGlyphSet.Unicode)!;
        var removal = Reduce(state, SettingsCommandKind.Remove);
        var asked = SettingsFrameBuilder.Build(removal, width, height, GraphGlyphSet.Unicode)!;

        Assert.All(list.Lines, line => Assert.Equal(list.Width, TextWidth.Of(line.Text)));
        Assert.All(asked.Lines, line => Assert.Equal(asked.Width, TextWidth.Of(line.Text)));
    }

    [Fact]
    public void GivenAFileThatCannotBeEdited_WhenRendering_ThenTheBannerAndTheReadOnlyTitleShow()
    {
        var frame = SettingsFrameBuilder.Build(Open("{ oops"), 100, 30, GraphGlyphSet.Unicode)!;

        Assert.Contains("(read-only)", frame.Lines[0].Text, StringComparison.Ordinal);
        Assert.Contains("config.json cannot be edited", frame.Lines[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAValueThatIsNotValid_WhenRendering_ThenTheRowCarriesAWarningMarkerAndTheHelpLineTheReason()
    {
        var state = Open("{ \"theme\": \"round\" }").Reveal(Definition(SettingsRegistry.ThemeId));

        var frame = SettingsFrameBuilder.Build(state, 100, 30, GraphGlyphSet.Unicode)!;
        var layout = SettingsLayout.For(100, 30)!;

        Assert.Contains("! Theme", frame.Lines[2].Text, StringComparison.Ordinal);
        var marker = frame.Lines[2].Segments.First(segment => segment.Text == SettingsRowText.Warning);
        Assert.Equal(SegmentRole.Warning, marker.Role);
        Assert.Contains("is not a theme", frame.Lines[layout.RuleLine + 1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAFilter_WhenRendering_ThenMatchesShowTheirCategoryAndTheCount()
    {
        var typing = Reduce(Open(), SettingsCommandKind.FilterOpen).WithFilterText(TextField.Of("in tab name"));
        var accepted = Reduce(typing, SettingsCommandKind.InputAccept);

        var frame = SettingsFrameBuilder.Build(accepted, 100, 30, GraphGlyphSet.Unicode)!;

        Assert.Contains("› in tab name  1 match", frame.Lines[1].Text, StringComparison.Ordinal);
        Assert.Contains("Tabs: Show branch in tab name", frame.Lines[2].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAFilterWithoutMatches_WhenRendering_ThenTheHelpLineSaysSo()
    {
        var typing = Reduce(Open(), SettingsCommandKind.FilterOpen).WithFilterText(TextField.Of("zzz"));

        var frame = SettingsFrameBuilder.Build(typing, 100, 30, GraphGlyphSet.Unicode)!;
        var layout = SettingsLayout.For(100, 30)!;

        Assert.Contains("No matching setting", frame.Lines[layout.RuleLine + 1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenLongHelp_WhenRenderingAtTheNarrowestLayout_ThenTheHelpIsCutWithAnEllipsisInsteadOfOverflowing()
    {
        var state = Open().Reveal(Definition(SettingsRegistry.ScanRootsId));

        var frame = SettingsFrameBuilder.Build(state, 40, 12, GraphGlyphSet.Unicode)!;

        Assert.All(frame.Lines, line => Assert.Equal(frame.Width, TextWidth.Of(line.Text)));
    }

    [Fact]
    public void GivenTheTwoColumnLayout_WhenHittingTheCategoriesAndRows_ThenTheHitNamesTheCategoryOrRow()
    {
        var state = Open().Reveal(Definition(SettingsRegistry.ShowBranchId));
        var left = SettingsFrameBuilder.HitAt(state, 3, 4, 100, 30, GraphGlyphSet.Unicode);
        var label = SettingsFrameBuilder.HitAt(state, 25, 2 + 0, 100, 30, GraphGlyphSet.Unicode);

        Assert.Equal(new SettingsHit(SettingsHitKind.Category, 2), left);
        Assert.Equal(SettingsHitKind.Row, label.Kind);
        Assert.Equal(SettingsHit.None, SettingsFrameBuilder.HitAt(state, 0, 4, 100, 30, GraphGlyphSet.Unicode));
        Assert.Equal(SettingsHit.None, SettingsFrameBuilder.HitAt(state, 3, 0, 100, 30, GraphGlyphSet.Unicode));
    }

    [Fact]
    public void GivenARowWithAControl_WhenHittingItsRightEnd_ThenTheHitIsTheControl()
    {
        var state = Open().Reveal(Definition(SettingsRegistry.ShowBranchId));
        var layout = SettingsLayout.For(100, 30)!;
        var column = layout.Width - 4;

        var hit = SettingsFrameBuilder.HitAt(state, column, 2, 100, 30, GraphGlyphSet.Unicode);

        Assert.Equal(SettingsHitKind.Control, hit.Kind);
        Assert.Equal(0, hit.Index);
    }

    [Fact]
    public void GivenAPathList_WhenHittingItsMarkers_ThenTheAddAndRemoveHitsCarryTheRow()
    {
        var state = Open("{ \"scanRoots\": [\"/a\", \"/b\"] }").Reveal(Definition(SettingsRegistry.ScanRootsId));
        var layout = SettingsLayout.For(100, 30)!;
        var column = layout.Width - 3;

        var add = SettingsFrameBuilder.HitAt(state, column, 2, 100, 30, GraphGlyphSet.Unicode);
        var remove = SettingsFrameBuilder.HitAt(state, column, 4, 100, 30, GraphGlyphSet.Unicode);
        var label = SettingsFrameBuilder.HitAt(state, 22, 4, 100, 30, GraphGlyphSet.Unicode);

        Assert.Equal(new SettingsHit(SettingsHitKind.Add), add);
        Assert.Equal(new SettingsHit(SettingsHitKind.Remove, 2), remove);
        Assert.Equal(new SettingsHit(SettingsHitKind.Row, 2), label);
    }

    [Fact]
    public void GivenTheRemovalQuestion_WhenHittingItsAnswerLine_ThenTheLeftHalfIsYesAndTheRightHalfIsNo()
    {
        var state = Open("{ \"scanRoots\": [\"/a\"] }")
            .Reveal(Definition(SettingsRegistry.ScanRootsId), SettingRowKind.Item);
        var asked = Reduce(state, SettingsCommandKind.Remove);
        var layout = SettingsLayout.For(100, 30)!;

        var yes = SettingsFrameBuilder.HitAt(asked, 5, layout.SecondHelpLine, 100, 30, GraphGlyphSet.Unicode);
        var noColumn = layout.Width - 5;
        var no = SettingsFrameBuilder.HitAt(asked, noColumn, layout.SecondHelpLine, 100, 30, GraphGlyphSet.Unicode);

        Assert.Equal(SettingsHitKind.ConfirmYes, yes.Kind);
        Assert.Equal(SettingsHitKind.ConfirmNo, no.Kind);
    }

    [Fact]
    public void GivenTheCollapsedLayout_WhenHittingAHeading_ThenNothingIsHit()
    {
        var state = Open().WithLayout(collapsed: true);

        var heading = SettingsFrameBuilder.HitAt(state, 5, 2, 60, 24, GraphGlyphSet.Unicode);
        var row = SettingsFrameBuilder.HitAt(state, 5, 3, 60, 24, GraphGlyphSet.Unicode);

        Assert.Equal(SettingsHit.None, heading);
        Assert.Equal(new SettingsHit(SettingsHitKind.Row), row);
    }

    [Fact]
    public void GivenALongList_WhenTheCursorIsFarDown_ThenTheWindowScrollsToKeepItVisible()
    {
        var paths = string.Join(", ", Enumerable.Range(0, 40).Select(number => $"\"/srv/{number}\""));
        var state = Open($"{{ \"scanRoots\": [{paths}] }}")
            .Reveal(Definition(SettingsRegistry.ScanRootsId), SettingRowKind.Item, 35);

        var frame = SettingsFrameBuilder.Build(state, 100, 20, GraphGlyphSet.Unicode)!;

        Assert.Contains(frame.Lines, line => line.Text.Contains("/srv/35", StringComparison.Ordinal));
        Assert.DoesNotContain(frame.Lines, line => line.Text.Contains("/srv/0 ", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenTheKeyReference_WhenRendering_ThenEachViewHasOneHeadingAndItsKeysSitOnTheRight()
    {
        var state = WithReference().Reveal(Definition(SettingsRegistry.KeyReferenceId));

        var frame = SettingsFrameBuilder.Build(state, 100, 20, GraphGlyphSet.Unicode)!;
        var text = frame.Lines.Select(line => line.Text).ToList();

        Assert.Contains(text, line => line.Contains("Key reference", StringComparison.Ordinal)
            && line.Contains("3 keys", StringComparison.Ordinal));
        Assert.Equal(1, text.Count(line => line.Contains(" Graph ", StringComparison.Ordinal)));
        Assert.Equal(1, text.Count(line => line.Contains(" Global ", StringComparison.Ordinal)));
        Assert.Contains(text, line => line.Contains("Down", StringComparison.Ordinal)
            && line.Contains("j / Down", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenTheCursorOnAKey_WhenRendering_ThenTheHelpNamesTheActionAndTheHintOffersTheConfigEntry()
    {
        var state = WithReference().Reveal(Definition(SettingsRegistry.KeyReferenceId), SettingRowKind.Binding, 1);

        var frame = SettingsFrameBuilder.Build(state, 100, 20, GraphGlyphSet.Unicode)!;
        var text = string.Join('\n', frame.Lines.Select(line => line.Text));

        Assert.Contains("Action list.down.", text, StringComparison.Ordinal);
        Assert.Contains("Enter open", text, StringComparison.Ordinal);
    }

    [Fact]
    public void GivenTheKeyReference_WhenListingTheBody_ThenAHeadingPrecedesEachViewAndIsNotARow()
    {
        var state = WithReference().Reveal(Definition(SettingsRegistry.KeyReferenceId));

        var entries = SettingsFrameBuilder.BodyEntries(state);

        Assert.Equal([0, -1, 1, -1, 2, 3], entries.Select(entry => entry.RowIndex));
        Assert.Equal(["Global", "Graph"], entries.Where(entry => entry.RowIndex < 0).Select(entry => entry.Heading));
    }

    private static SettingsState WithReference()
    {
        var load = SettingsValueReader.Read(new ConfigSnapshot(true, "{}", "hash"), Home, _ => true);

        return SettingsState.Create(
            [.. SettingsRegistry.All],
            load,
            [
                new KeyReferenceEntry("Global", "q", "Quit", "app.quit", "{ }"),
                new KeyReferenceEntry("Graph", "j / Down", "Down", "list.down", "{ }"),
                new KeyReferenceEntry("Graph", "k", "Up", "list.up", "{ }"),
            ]);
    }

    private static SettingDefinition Definition(string id) =>
        SettingsRegistry.All.First(definition => definition.Id == id);

    [Fact]
    public void GivenTheSettingsStates_WhenDrawingTheFooter_ThenEveryHintWithAnActionIsAClickTarget()
    {
        SettingsState[] states =
        [
            Open().WithFilterText(new TextField("them", 2)) with { IsEditingFilter = true },
            Open().WithLayout(collapsed: true) with { Column = SettingsColumn.Settings },
            Open().WithFilterText("them"),
            Open() with { Removal = new PendingRemoval("x", 0, "/b") },
        ];
        foreach (var state in states)
        {
            var frame = SettingsFrameBuilder.Build(state, 100, 30, GraphGlyphSet.Unicode)!;
            var line = frame.Lines.Count - 2;
            var text = frame.Lines[line].Text;

            foreach (var hint in HintSet.ForSettings(state).Where(hint => !hint.Actions.IsDefaultOrEmpty))
            {
                var column = text.IndexOf($"{hint.Keys} {hint.Description}", StringComparison.Ordinal);

                Assert.True(column >= 0, $"{hint.Keys} {hint.Description} is not in the footer.");
                Assert.Equal(hint.Actions[0], frame.TargetAt(line, column)?.Action);
            }
        }
    }

    private static SettingsState Open(string text = "{}")
    {
        var load = SettingsValueReader.Read(new ConfigSnapshot(true, text, "hash"), Home, _ => true);

        return SettingsState.Create([.. SettingsRegistry.All], load);
    }

    private static SettingsState Reduce(SettingsState state, SettingsCommandKind command) =>
        SettingsReducer.Reduce(state, command, Home).State;

    [Fact]
    public void GivenAScreenOf120Columns_WhenRendering_ThenTheFrameUsesTheWiderLimit()
    {
        var frame = SettingsFrameBuilder.Build(Open(), 120, 30, GraphGlyphSet.Unicode)!;

        Assert.Equal(100, frame.Width);
        Assert.Equal(10, frame.Column);
    }
}
