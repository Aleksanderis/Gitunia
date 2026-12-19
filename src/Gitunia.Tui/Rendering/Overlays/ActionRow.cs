using Gitunia.Core.Hints;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Mouse;
using Gitunia.Tui.Rendering.Graph;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Overlays;

/// <summary>
/// The rows of a screen that shows what its keys do to the highlighted line (the reflog, the blame view, the file
/// history): chips with the key and its label side by side, drawn like the footer and wrapping where the next one would
/// not fit (<see cref="HintChipRows"/>). The label is the <see cref="KeyHint.ChipLabel"/> of the screen's
/// <see cref="HintSet"/>; the hints without one are the footer's. Also the answer rows of the dialogs.
/// </summary>
public static class ActionRow
{
    private const string AnswerGap = "  ";

    /// <summary>The hints that are chips of their own.</summary>
    /// <param name="hints">The declared hints of a screen.</param>
    public static List<KeyHint> RowsOf(IEnumerable<KeyHint> hints) =>
        [.. hints.Where(hint => !string.IsNullOrEmpty(hint.ChipLabel))];

    /// <summary>The hints the footer draws: those that are not drawn as chips.</summary>
    /// <param name="hints">The declared hints of a screen.</param>
    public static List<KeyHint> FooterOf(IEnumerable<KeyHint> hints) =>
        [.. hints.Where(hint => hint.ChipLabel is null)];

    /// <summary>
    /// The chips of the hints of <see cref="RowsOf"/>, without keys: <see cref="Flow"/> looks them up.
    /// </summary>
    /// <param name="hints">The declared hints of a screen.</param>
    public static HintChip[] ChipsOf(IEnumerable<KeyHint> hints) =>
    [
        .. RowsOf(hints).Select(hint => new HintChip(hint.ChipLabel!, DefaultMouseMap.ClickViewOf(hint.Actions[0])!)),
    ];

    /// <summary>The chips with their keys from the keymap, split into the rows of a frame.</summary>
    /// <param name="chips">The chips of one group.</param>
    /// <param name="keyView">The keymap view the chips sit in.</param>
    /// <param name="width">The frame width.</param>
    /// <param name="keys">The lookup; null uses the default keymap.</param>
    public static List<List<HintChip>> Flow(
        IEnumerable<HintChip> chips,
        string keyView,
        int width,
        ChipKeys? keys = null) =>
        HintChipRows.Flow(HintChipRows.WithKeys(chips, keys, keyView), width);

    /// <summary>
    /// The key of the action in the keymap: the shortest binding in <paramref name="keyView"/> (Normal mode unless
    /// <paramref name="mode"/> says otherwise), empty when the action has none, so a removed key is not advertised.
    /// </summary>
    /// <param name="action">The action the row stands for.</param>
    /// <param name="keyView">The keymap view the row sits in.</param>
    /// <param name="mode">The key mode the keys are looked up in.</param>
    /// <param name="keys">The lookup; null uses the default keymap.</param>
    public static string KeysOf(
        ActionId action,
        string keyView,
        KeyMode mode = KeyMode.Normal,
        ChipKeys? keys = null) =>
        (keys ?? ChipKeys.Default).ForAction(action, keyView, mode) ?? string.Empty;

    /// <summary>
    /// One answer row of a dialog: the key, two spaces, then what the answer does (a confirm dialog's yes and no, the
    /// parents of the mainline question); each is a row of its own so a click can answer it.
    /// </summary>
    /// <param name="keys">The key text.</param>
    /// <param name="label">What the answer does.</param>
    /// <param name="width">The frame width.</param>
    /// <param name="glyphs">The characters to draw with.</param>
    /// <param name="isAvailable">False draws the row dimmed (an answer that is not possible).</param>
    public static StyledLine Answer(string keys, string label, int width, GraphGlyphSet glyphs, bool isAvailable = true)
    {
        var builder = new LineBuilder(OverlayBox.InnerWidth(width), glyphs.Ellipsis)
            .Append($" {keys}", isAvailable ? SegmentRole.KeyLabel : SegmentRole.Faint)
            .Append($"{AnswerGap}{label}", isAvailable ? SegmentRole.Plain : SegmentRole.Faint);

        return OverlayBox.Wrap(builder.Build(), glyphs);
    }
}
