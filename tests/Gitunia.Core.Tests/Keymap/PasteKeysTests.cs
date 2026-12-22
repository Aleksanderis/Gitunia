using Gitunia.Core.Keymap;
using Xunit;

namespace Gitunia.Core.Tests.Keymap;

[Trait("Os", "Independent")]
public class PasteKeysTests
{
    [Theory]
    [InlineData("https://example.com/a.git", "https://example.com/a.git")] // Every character is one printable key.
    [InlineData("Enter", "Enter")] // A text that spells a named key stays typed letters.
    [InlineData("git@host:a/b.git\r\n\n", "git@host:a/b.git")] // Trailing line breaks are dropped, never Enter.
    [InlineData("\nfix\r\n\r\nthe bug\r", "fix the bug")] // Each run of line breaks in the middle is one space.
    [InlineData("a\tb\u001bc\u0007", "a bc")] // Tabs are spaces, other control characters are dropped.
    [InlineData("", "")]
    public void GivenPastedText_WhenConverting_ThenItIsTypedAsPrintableKeys(string text, string expected)
    {
        var keys = PasteKeys.FromText(text);

        Assert.Equal(expected, string.Concat(keys.Select(key => key.Name)));
        Assert.All(keys, key => Assert.True(key.IsPrintable));
    }

    [Fact]
    public void GivenAnEmojiAndACombiningMark_WhenConverting_ThenEachStaysOneKey()
    {
        var keys = PasteKeys.FromText("\U0001F600e\u0301");

        Assert.Equal(["\U0001F600", "e\u0301"], keys.Select(key => key.Name));
    }
}
