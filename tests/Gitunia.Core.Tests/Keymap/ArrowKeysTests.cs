using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Xunit;

namespace Gitunia.Core.Tests.Keymap;

/// <summary>Every vim direction key has its arrow twin (#1587, #1588), and the two are shown as one entry.</summary>
[Trait("Os", "Independent")]
public class ArrowKeysTests
{
    private const string Leader = "<space>";

    // In these views the letters are typed text; only the Ctrl keys that move the list are bound.
    private static readonly string[] TextInputViews =
    [
        DefaultKeymap.PickerView,
        DefaultKeymap.PaletteView,
        DefaultKeymap.FilterListView,
    ];

    [Fact]
    public void GivenTheDefaultKeymap_WhenWalkingEveryDirectionKey_ThenItsArrowTwinRunsTheSameAction()
    {
        var bindings = DefaultKeymap.Create().Bindings;

        var missing = bindings
            .Where(binding => !IsException(binding))
            .Where(binding => ArrowKeys.TwinOf(binding.Sequence) is { } twin && !bindings.Any(other =>
                other.Mode == binding.Mode && other.View == binding.View && other.Action == binding.Action
                && other.Sequence.Equals(twin)))
            .Select(binding => $"{binding.View} {binding.Mode} {binding.Sequence} {binding.Action}");

        Assert.Empty(missing);
    }

    [Theory]
    [InlineData("j", "j/↓")]
    [InlineData("h", "h/←")]
    [InlineData("Ctrl-k", "Ctrl-k/↑")]
    [InlineData("Ctrl-w l", "Ctrl-w l/→")]
    public void GivenAKeyAndItsTwin_WhenShown_ThenTheyAreOneEntry(string keys, string expected)
    {
        var sequence = KeySequenceParser.Parse(keys);

        var shown = ArrowKeys.Display([sequence, ArrowKeys.TwinOf(sequence)!]);

        Assert.Equal([expected], shown);
    }

    [Fact]
    public void GivenOnlyTheLetterIsBound_WhenShown_ThenNoArrowIsNamed() =>
        Assert.Equal(["j"], ArrowKeys.Display([KeySequenceParser.Parse("j")]));

    [Fact]
    public void GivenShownArrowSigns_WhenSpelled_ThenTheyCanBeFilteredByName() =>
        Assert.Equal("h/Left j/Down", ArrowKeys.Spelled("h/← j/↓"));

    // Leader chords are mnemonics, not directions, and `il` names the line text object.
    private static bool IsException(KeyBinding binding) =>
        TextInputViews.Contains(binding.View)
        || binding.Action == ActionIds.VisualSelectLine
        || binding.Sequence.ToString().StartsWith(Leader, StringComparison.OrdinalIgnoreCase);
}
