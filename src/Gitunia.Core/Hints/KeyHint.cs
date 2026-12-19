using System.Collections.Immutable;
using Gitunia.Core.Keymap.Models;

namespace Gitunia.Core.Hints;

/// <summary>
/// One key hint: the keys and what they do. Declared once in <see cref="HintSet"/>; the status bar, the footers of the
/// overlays and the chip rows all draw from it, and a click on it runs its action.
/// </summary>
/// <param name="Keys">The keys in the notation of <c>docs/internal/ux-keymap.md</c> (<c>Ctrl-d</c>, <c>gg</c>).</param>
/// <param name="Description">
/// What the keys do, never empty. Short on purpose, it does not come from the action titles.
/// </param>
/// <param name="Actions">
/// The action each slash-separated alternative in <paramref name="Keys"/> triggers, in order; a test checks the default
/// keymap binds them so. A click on the key of an alternative runs its action, a click on the description the first.
/// </param>
/// <param name="ChipLabel">
/// The plain words of the hint's chip on the screens that show their actions in chip rows (the reflog, the blame view,
/// the file history); null for a footer hint, empty for one that is neither a chip nor in the footer.
/// </param>
public sealed record KeyHint(
    string Keys,
    string Description,
    ImmutableArray<ActionId> Actions,
    string? ChipLabel = null);
