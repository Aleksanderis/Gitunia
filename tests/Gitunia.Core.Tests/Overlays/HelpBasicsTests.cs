using Gitunia.Core.Keymap;
using Gitunia.Core.Overlays;
using Xunit;

namespace Gitunia.Core.Tests.Overlays;

public class HelpBasicsTests
{
    private static readonly KeyBindingTable Table = DefaultKeymap.Create();

    [Fact]
    public void GivenTheDefaultKeymap_WhenBuildingTheBasics_ThenAboutTenKeysShowInFourPlainGroups()
    {
        var page = HelpBasics.Build(Table);

        Assert.Equal(
            ["Move and open", "Switch pane", "Commands and search", "Help and quit"],
            page.Sections.Select(section => section.Title));
        Assert.InRange(page.Rows.Count(), 8, 12);
    }

    [Fact]
    public void GivenTheDefaultKeymap_WhenBuildingTheBasics_ThenEveryActionRowHasABoundKeyAndEveryLiteralKeyIsBound()
    {
        var rows = HelpBasics.Build(Table).Rows.ToList();

        Assert.All(rows, row => Assert.NotEmpty(row.Keys));
        Assert.All(
            rows.Where(row => row.Action is not null),
            row => Assert.Contains(Table.Bindings, binding => binding.Action == row.Action));
        Assert.Contains(Table.Bindings, binding => KeyFormatter.Display(binding.Sequence) == "Enter");
        Assert.Contains(Table.Bindings, binding => binding.Action == ActionIds.Cancel
            && KeyFormatter.Display(binding.Sequence) == "Esc");
        Assert.Contains(Table.Bindings, binding => KeyFormatter.Display(binding.Sequence).StartsWith(
            HelpBasics.LeaderKey,
            StringComparison.Ordinal));
    }

    [Fact]
    public void GivenTheDefaultKeymap_WhenBuildingTheBasics_ThenTheArrowsAreShownOnlyAsTheAlternativeOfJAndK()
    {
        var rows = HelpBasics.Build(Table).Rows.ToList();

        var move = Assert.Single(rows, row => row.Keys == "j/k");
        Assert.Equal("Down/Up", move.Also);
        Assert.DoesNotContain(rows, row => row.Keys.Contains("Left", StringComparison.Ordinal)
            || row.Keys.Contains("Right", StringComparison.Ordinal) || row.Also.Contains("Left", StringComparison.Ordinal));
    }

    [Fact]
    public void GivenAKeyThatWasRebound_WhenBuildingTheBasics_ThenTheRowShowsTheNewKey()
    {
        var quitBindings = Table.Bindings.Where(binding => binding.Action == ActionIds.AppQuit).ToList();
        var rebound = Table.WithBindings(Table.Bindings.Select(binding => binding.Action == ActionIds.AppQuit
            && KeyFormatter.Display(binding.Sequence) == "q"
                ? binding with { Sequence = KeySequenceParser.Parse("Z") }
                : binding));

        var quit = Assert.Single(HelpBasics.Build(rebound).Rows, row => row.Action == ActionIds.AppQuit);

        Assert.NotEmpty(quitBindings);
        Assert.Equal("Z", quit.Keys);
    }

    [Fact]
    public void GivenAllPaneMoveKeysUnbound_WhenBuildingTheBasics_ThenNoRowShowsEmptyKeys()
    {
        var unbound = Table.WithBindings(Table.Bindings.Where(binding => !binding.Action.Value.StartsWith(
            "pane.focus-",
            StringComparison.Ordinal)));

        var rows = HelpBasics.Build(unbound).Rows.ToList();

        Assert.All(rows, row => Assert.DoesNotContain("//", row.Keys, StringComparison.Ordinal));
        Assert.DoesNotContain(rows, row => row.Description.Contains("The pane to the left", StringComparison.Ordinal));
    }
}
