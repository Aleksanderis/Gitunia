using Gitunia.Core.Keymap;
using Gitunia.Core.Overlays;
using Gitunia.Core.Tests.Keymap;
using Xunit;

namespace Gitunia.Core.Tests.Overlays;

/// <summary>The which-key popup names an arrow twin on the row of its letter (#1588).</summary>
[Trait("Os", "Independent")]
public class WhichKeyArrowTests
{
    [Fact]
    public void GivenCtrlWPending_WhenBuildingTheRows_ThenEachDirectionIsOneRowNamingBothKeys()
    {
        var engine = new KeymapEngine(DefaultKeymap.Create());
        var feeder = new KeyFeeder(engine);
        feeder.Feed("Ctrl-w");
        var continuations = engine.Continuations(feeder.State, DefaultKeymap.GraphView);

        var rows = WhichKeyBuilder.Build(continuations, KeySequenceParser.Parse("Ctrl-w"));

        var keys = rows.Select(row => row.Key).ToList();
        Assert.Subset(keys.ToHashSet(), new HashSet<string> { "h/←", "j/↓", "k/↑", "l/→" });
        Assert.DoesNotContain(keys, key => key is "Left" or "Down" or "Up" or "Right");
    }
}
