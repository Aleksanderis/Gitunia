using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Overlays;
using Gitunia.Core.Sidebar;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Overlays;
using Gitunia.Tui.Rendering.Styling;
using Xunit;

namespace Gitunia.Tui.Tests.Rendering.Overlays;

[Trait("Os", "Independent")]
public class ContextMenuFrameBuilderTests
{
    private const int GraphMenuGroups = 5;

    private static readonly KeyBindingTable Table = DefaultKeymap.Create();

    private static PaletteState Menu(int selected = 0) => new(
        ContextMenuBuilder.Build(Table, DefaultKeymap.GraphView, RowActions.OfGraphRow),
        selectedIndex: selected);

    private static OverlayFrame Frame(PaletteState menu, MenuAnchor anchor, int width = 80, int height = 24) =>
        ContextMenuFrameBuilder.Build(menu, anchor, width, height, GraphGlyphSet.Unicode)!;

    [Fact]
    public void GivenAnAnchor_WhenBuilding_ThenTheMenuHangsUnderTheRowWithTitleAndKeysAtTheRight()
    {
        var frame = Frame(Menu(), new MenuAnchor(4, 1), height: 40);

        Assert.Equal(6, frame.Column);
        Assert.Equal(2, frame.Row);
        Assert.Equal(" Actions".PadRight(frame.Width), frame.Lines[0].Text);
        Assert.Contains("Branch", frame.Lines[1].Text, StringComparison.Ordinal);
        Assert.Contains("Switch", frame.Lines[4].Text, StringComparison.Ordinal);
        Assert.EndsWith("<space>bs │", frame.Lines[4].Text, StringComparison.Ordinal);
        Assert.Equal(RowActions.OfGraphRow.Count + GraphMenuGroups + (GraphMenuGroups - 1) + 2, frame.Height);
        Assert.All(frame.Lines, line => Assert.Equal(frame.Width, line.Text.Length));
    }

    [Fact]
    public void GivenTheGraphMenu_WhenBuilding_ThenABlankLinePrecedesEachSubheaderButTheFirst()
    {
        var frame = Frame(Menu(), new MenuAnchor(0, 0), height: 60);
        var texts = frame.Lines.Select(line => line.Text).ToList();
        var headers = frame.Lines.Select((line, index) => (line, index))
            .Where(pair => pair.line.Segments.Any(segment => segment.Role == SegmentRole.Heading))
            .Select(pair => pair.index).ToList();

        Assert.Equal(GraphMenuGroups, headers.Count);
        Assert.Equal(1, headers[0]);
        Assert.All(headers.Skip(1), index => Assert.Equal(string.Empty, texts[index - 1].Trim('│', ' ')));
        Assert.Contains("Navigate", texts[headers[^1]], StringComparison.Ordinal);
    }

    [Fact]
    public void GivenAScreenTooShortForTheGaps_WhenBuilding_ThenGapsGoBeforeRows()
    {
        var entries = RowActions.OfGraphRow.Count + GraphMenuGroups;
        var height = entries + 2 + 1;

        var frame = Frame(Menu(), new MenuAnchor(0, 0), height: height);

        Assert.Equal(entries + 2, frame.Height);
        Assert.DoesNotContain(frame.Lines, line => line.Text.Trim('│', ' ').Length == 0);
    }

    [Fact]
    public void GivenGaps_WhenAskingForAnEntry_ThenAGapLineIsNoEntry()
    {
        var menu = Menu();
        var hits = Enumerable.Range(0, 60)
            .Select(line => ContextMenuFrameBuilder.EntryIndexAt(menu, line, 60)).ToList();

        Assert.Equal(RowActions.OfGraphRow.Count, hits.Count(hit => hit is not null));
        var found = hits.Where(hit => hit is not null).Select(hit => hit!.Value);
        Assert.Equal(Enumerable.Range(0, RowActions.OfGraphRow.Count), found);
    }

    [Fact]
    public void GivenARowNearTheBottom_WhenBuilding_ThenTheMenuHangsAboveIt()
    {
        var frame = Frame(Menu(), new MenuAnchor(0, 38), height: 40);

        Assert.Equal(38 - frame.Height, frame.Row);
    }

    [Fact]
    public void GivenARowNearTheRightEdge_WhenBuilding_ThenTheMenuStaysOnScreen()
    {
        var frame = Frame(Menu(), new MenuAnchor(78, 3), width: 80);

        Assert.Equal(80 - frame.Width, frame.Column);
    }

    [Fact]
    public void GivenAShortScreen_WhenBuilding_ThenTheMenuScrollsAndTheHighlightStaysVisible()
    {
        var menu = Menu(selected: RowActions.OfGraphRow.Count - 1);

        var frame = Frame(menu, new MenuAnchor(0, 0), height: 8);

        Assert.True(frame.Height <= 8);
        Assert.Contains("Copy", string.Join('\n', frame.Lines.Select(line => line.Text)), StringComparison.Ordinal);
        Assert.Equal(RowActions.OfGraphRow.Count - 1, ContextMenuFrameBuilder.EntryIndexAt(menu, frame.Height - 2, 8));
    }

    [Fact]
    public void GivenATinyScreen_WhenBuilding_ThenThereIsNoFrame()
    {
        Assert.Null(ContextMenuFrameBuilder.Build(Menu(), new MenuAnchor(0, 0), 10, 24, GraphGlyphSet.Unicode));
        Assert.Null(ContextMenuFrameBuilder.Build(Menu(), new MenuAnchor(0, 0), 80, 3, GraphGlyphSet.Unicode));
    }

    [Fact]
    public void GivenTheBorderLines_WhenAskingForAnEntry_ThenNoneIsReturned()
    {
        var menu = Menu();

        Assert.Null(ContextMenuFrameBuilder.EntryIndexAt(menu, 0, 24));
        Assert.Null(ContextMenuFrameBuilder.EntryIndexAt(menu, 1, 24));
        Assert.Equal(0, ContextMenuFrameBuilder.EntryIndexAt(menu, 2, 24));
        Assert.Null(ContextMenuFrameBuilder.EntryIndexAt(menu, RowActions.OfGraphRow.Count + GraphMenuGroups + 1, 24));
    }

    [Theory]
    [InlineData(SidebarRowKind.LocalBranch, SidebarSection.Branches)]
    [InlineData(SidebarRowKind.Tag, SidebarSection.Tags)]
    [InlineData(SidebarRowKind.Section, SidebarSection.Worktrees)]
    [InlineData(SidebarRowKind.Worktree, SidebarSection.Worktrees)]
    [InlineData(SidebarRowKind.Stash, SidebarSection.Stashes)]
    [InlineData(SidebarRowKind.Section, SidebarSection.Stashes)]
    [InlineData(SidebarRowKind.Section, SidebarSection.Branches)]
    [InlineData(SidebarRowKind.Section, SidebarSection.Tags)]
    public void GivenAFormerHeaderChipAction_WhenLookingInTheMenus_ThenTheSectionRowsOfferIt(
        SidebarRowKind kind,
        SidebarSection section)
    {
        // The chips are dropped (#469): every action a chip ran must be in the menu of the section's rows.
        var itemKind = section switch
        {
            SidebarSection.Branches => SidebarRowKind.LocalBranch,
            SidebarSection.Tags => SidebarRowKind.Tag,
            SidebarSection.Worktrees => SidebarRowKind.Worktree,
            _ => SidebarRowKind.Stash,
        };
        var offered = new[] { SidebarRowKind.Section, itemKind }
            .SelectMany(rowKind => RowActions.OfSidebarRow(Row(rowKind, section)))
            .ToHashSet();

        var missing = ChipActions[section].Where(action => !offered.Contains(action)).ToList();

        Assert.Empty(missing);
        Assert.NotEmpty(RowActions.OfSidebarRow(Row(kind, section)));
    }

    public static TheoryData<string, int> EveryMenuAtEveryWidth()
    {
        var data = new TheoryData<string, int>();
        foreach (var name in MenuNames)
        {
            foreach (var width in new[] { 100, 120, 160 })
            {
                data.Add(name, width);
            }
        }

        return data;
    }

    private static readonly string[] MenuNames =
    [
        "graph", "graph-root", "local", "remote-branch", "tag", "worktree", "stash",
        .. Enum.GetValues<SidebarSection>().Select(section => $"section-{section}"),
    ];

    private static string ViewOf(string name) =>
        name.StartsWith("graph", StringComparison.Ordinal) ? DefaultKeymap.GraphView : DefaultKeymap.SidebarView;

    private static IReadOnlyList<ActionId> ActionsOf(string name) => name switch
    {
        "graph" => RowActions.OfGraphRowFor(true, false),
        "graph-root" => RowActions.OfGraphRowFor(true, true),
        "local" => SidebarActions(SidebarRowKind.LocalBranch, SidebarSection.Branches),
        "remote-branch" => SidebarActions(SidebarRowKind.RemoteBranch, SidebarSection.Remotes),
        "tag" => SidebarActions(SidebarRowKind.Tag, SidebarSection.Tags),
        "worktree" => SidebarActions(SidebarRowKind.Worktree, SidebarSection.Worktrees),
        "stash" => SidebarActions(SidebarRowKind.Stash, SidebarSection.Stashes),
        _ => SidebarActions(SidebarRowKind.Section, Enum.Parse<SidebarSection>(name["section-".Length..])),
    };

    private static IReadOnlyList<ActionId> SidebarActions(SidebarRowKind kind, SidebarSection section) =>
        RowActions.OfSidebarRow(Row(kind, section));

    [Theory]
    [MemberData(nameof(EveryMenuAtEveryWidth))]
    public void GivenAnyRowMenu_WhenBuildingOnAWideScreen_ThenNoRowIsCut(string name, int width)
    {
        var entries = ContextMenuBuilder.Build(Table, ViewOf(name), ActionsOf(name));
        if (entries.Count == 0)
        {
            return;
        }

        var menu = new PaletteState(entries, selectedIndex: 0);
        var frame = ContextMenuFrameBuilder.Build(menu, new MenuAnchor(0, 0), width, 60, GraphGlyphSet.Unicode)!;
        var text = string.Join('\n', frame.Lines.Select(line => line.Text));

        Assert.True(frame.Width <= width);
        if (width >= 120)
        {
            Assert.DoesNotContain("\u2026", text, StringComparison.Ordinal);
        }
    }

    // The actions the dropped header chips ran, per section.
    private static readonly Dictionary<SidebarSection, ActionId[]> ChipActions = new()
    {
        [SidebarSection.Branches] =
        [
            ActionIds.BranchCreate, ActionIds.BranchSwitch, ActionIds.MergeBranch, ActionIds.BranchRename,
            ActionIds.BranchDelete, ActionIds.BranchCreateOnly, ActionIds.MergeBranchNoFastForward,
            ActionIds.MergeBranchSquash, ActionIds.RebaseOnto, ActionIds.ResetBranch, ActionIds.PickCherry,
            ActionIds.PickRevert, ActionIds.BranchSetUpstream, ActionIds.BranchUnsetUpstream,
            ActionIds.BranchFastForward,
        ],
        [SidebarSection.Tags] =
        [
            ActionIds.TagCreate, ActionIds.MergeBranch, ActionIds.TagDelete, ActionIds.TagPush,
            ActionIds.TagDeleteRemote, ActionIds.MergeBranchNoFastForward, ActionIds.MergeBranchSquash,
            ActionIds.RebaseOnto, ActionIds.ResetBranch, ActionIds.PickCherry, ActionIds.PickRevert,
        ],
        [SidebarSection.Worktrees] =
        [
            ActionIds.WorktreeAdd, ActionIds.WorktreeRemove, ActionIds.WorktreeLock, ActionIds.WorktreeUnlock,
            ActionIds.WorktreePrune,
        ],
        [SidebarSection.Stashes] =
        [
            ActionIds.StashPush, ActionIds.StashApply, ActionIds.StashPop, ActionIds.StashDrop,
            ActionIds.StashPushUntracked,
        ],
    };

    private static SidebarRow Row(SidebarRowKind kind, SidebarSection section) =>
        new(kind, section, "x", string.Empty, null, false, false, 0, null, null);

    [Theory]
    [InlineData(false, 120, 24)]
    [InlineData(true, 120, 24)]
    [InlineData(false, 40, 12)]
    [InlineData(true, 40, 12)]
    public void GivenTheViewOptionsDropdown_WhenBuildingInAnyTierAndSize_ThenItIsTitledViewFitsAndListsEveryOption(
        bool isAscii,
        int width,
        int height)
    {
        var menu = new PaletteState(
            ContextMenuBuilder.Build(Table, DefaultKeymap.DiffView, RowActions.ViewOptions, grouped: false));
        var glyphs = isAscii ? GraphGlyphSet.Ascii : GraphGlyphSet.Unicode;

        var frame = ContextMenuFrameBuilder.Build(menu, new MenuAnchor(width - 12, 0), width, height, glyphs, "View")!;

        Assert.Contains("View", frame.Lines[0].Text, StringComparison.Ordinal);
        Assert.Equal(RowActions.ViewOptions.Count, frame.Lines.Count - 2);
        Assert.True(frame.Column + frame.Width <= width);
        Assert.True(frame.Row + frame.Height <= height);
        Assert.Contains("<space>vc", frame.Lines[^4].Text, StringComparison.Ordinal);
        Assert.Contains("<space>vr", frame.Lines[^3].Text, StringComparison.Ordinal);
        Assert.Contains("<space>z", frame.Lines[^2].Text, StringComparison.Ordinal);
        if (isAscii)
        {
            Assert.All(frame.Lines, line => Assert.All(line.Text, character => Assert.True(character < 128)));
        }
    }

    [Fact]
    public void GivenTheViewOptionsDropdownNearTheBottom_WhenBuilding_ThenItHangsAboveTheTitleRow()
    {
        var menu = new PaletteState(
            ContextMenuBuilder.Build(Table, DefaultKeymap.DiffView, RowActions.ViewOptions, grouped: false));

        var frame = ContextMenuFrameBuilder.Build(menu, new MenuAnchor(5, 20), 80, 24, GraphGlyphSet.Unicode, "View")!;

        Assert.Equal(20 - frame.Height, frame.Row);
    }

    [Fact]
    public void GivenAScreenTooSmallForOneOption_WhenBuildingTheDropdown_ThenThereIsNoFrame()
    {
        var menu = new PaletteState(
            ContextMenuBuilder.Build(Table, DefaultKeymap.DiffView, RowActions.ViewOptions, grouped: false));

        Assert.Null(ContextMenuFrameBuilder.Build(menu, new MenuAnchor(0, 0), 80, 3, GraphGlyphSet.Unicode, "View"));
    }
}
