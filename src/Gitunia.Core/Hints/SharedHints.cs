using Gitunia.Core.Keymap;
using Gitunia.Core.Text;

namespace Gitunia.Core.Hints;

// The hints that field initializers of several HintSet files use. Their own class, because C# does not say in which
// order the files of a partial class initialize their static fields.
internal static class SharedHints
{
    // j/k and the arrow keys move the highlight in every list (#1587); the arrows are drawn as ^ v in the ASCII tier.
    public static readonly KeyHint ListMove = new(
        "j/k/↓/↑",
        HintVerb.Move,
        [ActionIds.ListDown, ActionIds.ListUp, ActionIds.ListDown, ActionIds.ListUp]);
}
