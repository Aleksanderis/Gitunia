using Gitunia.Core.Editing;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Xunit;

namespace Gitunia.Core.Tests.Editing;

[Trait("Os", "Independent")]
public class EditorHostKeysTests
{
    [Fact]
    public void GivenCtrlC_WhenLookingUpItsCommand_ThenItIsCopy()
    {
        var command = EditorHostKeys.CommandOf(new KeyEvent("c", KeyModifiers.Ctrl));

        Assert.Equal(TextCommand.Copy, command);
    }

    [Fact]
    public void GivenAnUnboundKey_WhenLookingUpItsCommand_ThenThereIsNone()
    {
        Assert.Null(EditorHostKeys.CommandOf(new KeyEvent(KeyNames.Right, KeyModifiers.Shift)));
    }
}
