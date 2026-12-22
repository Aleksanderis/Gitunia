using System.Collections.Immutable;
using Gitunia.Core.Editing;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Text;

namespace Gitunia.Core.Overlays;

/// <summary>
/// What a prompt popup shows (ux.md, "Prompt popups"): a title, what the answer is for, an optional one-line
/// text field, extra lines under the field (the chosen candidate, the options of a choice) and the keys that
/// answer it. Plain data, so the text of a prompt is testable without a terminal; every prompt that asks for
/// text or a choice uses it.
/// </summary>
/// <param name="Title">The popup title, such as <c>New branch</c>.</param>
/// <param name="Lines">What the answer is for, one entry per paragraph (wrapped to the popup width).</param>
/// <param name="Input">The text typed so far and its caret; null for a prompt without a text field (a choice).</param>
/// <param name="Details">Rows under the field: the highlighted candidate, or the options of a choice.</param>
/// <param name="Hints">The keys that answer the prompt, such as <c>Enter create</c> and <c>Esc cancel</c>.</param>
/// <param name="Highlight">The row of <see cref="Details"/> drawn as the selection bar; -1 for none.</param>
/// <param name="Position">Text at the right end of the title bar, the position <c>2/5</c> (<see cref="Text.PositionText"/>); null for none.</param>
/// <param name="EmptyText">What the list says instead of rows (no match, loading), drawn in the empty-text role; null for none.</param>
/// <param name="Warning">What cannot be undone, drawn in the warning colour under the lines; null for none.</param>
public sealed record PromptPopup(
    string Title,
    IReadOnlyList<string> Lines,
    TextField? Input,
    IReadOnlyList<string> Details,
    IReadOnlyList<PromptHint> Hints,
    int Highlight = -1,
    string? Position = null,
    string? EmptyText = null,
    string? Warning = null)
{
    private static readonly PromptHint Cancel = new("Esc", HintVerb.Cancel, [ActionIds.Cancel]);

    private static readonly ImmutableArray<ActionId> Move =
        [ActionIds.ListDown, ActionIds.ListUp, ActionIds.ListDown, ActionIds.ListUp];

    /// <summary>The text between two hints of a prompt footer, also the gap the footer is drawn with.</summary>
    public const string HintGap = "   ";

    /// <summary>The hints as one line of text, for the status bar and tests.</summary>
    public string Hint => string.Join(HintGap, Hints.Select(hint => hint.Text));

    /// <summary>A prompt with a text field; <paramref name="acceptLabel"/> names what <c>Enter</c> does.</summary>
    public static PromptPopup ForText(string title, string context, TextField input, string acceptLabel) =>
        new(title, [context], input, [], [Accept(acceptLabel), Cancel]);

    /// <summary>
    /// A prompt whose text filters candidates (see <see cref="Prompts.PromptPicker"/>). <paramref name="rows"/> is the
    /// visible candidate list with its highlighted row (-1 for none) and the <c>n/m</c> position for the title bar;
    /// <paramref name="acceptLabel"/> names what <c>Enter</c> does.
    /// </summary>
    public static PromptPopup ForFilter(
        string title,
        string context,
        TextField input,
        PickerWindow rows,
        string acceptLabel,
        bool canSelect = true) =>
        new(
            title,
            [context],
            input,
            rows.Rows,
            canSelect
                ?
                [
                    new(string.Empty, HintVerb.TypeToFilter),
                    new("↓/↑/Ctrl-j/k", HintVerb.Move, Move),
                    Accept(acceptLabel),
                    Cancel,
                ]
                : [new(string.Empty, HintVerb.TypeToFilter), Accept(acceptLabel), Cancel],
            Highlight: rows.Highlight,
            Position: rows.Position,
            EmptyText: rows.EmptyText);

    /// <summary>A prompt answered by one key; each option is written as <c>key  label</c>.</summary>
    public static PromptPopup ForChoice(string title, string context, IReadOnlyList<string> options) =>
        new(title, [context], null, options, [Cancel]);

    /// <summary>A dialog that Enter answers: one paragraph per line of <paramref name="text"/>, what cannot be
    /// undone below them and every key in the footer.</summary>
    public static PromptPopup ForDialog(
        string title,
        string text,
        string? warning,
        IReadOnlyList<PromptHint> hints) =>
        new(title, text.Split('\n'), null, [], hints, Warning: warning);

    /// <summary>The hint of Esc, which drops the prompt; <paramref name="label"/> names what it does.</summary>
    /// <param name="label">What Esc does.</param>
    public static PromptHint Dismiss(string label) => Cancel with { Label = label };

    /// <summary>The hint of Enter, which answers the prompt; <paramref name="label"/> names what it does.</summary>
    /// <param name="label">What Enter does.</param>
    public static PromptHint Accept(string label) => new("Enter", label, [ActionIds.InputAccept]);

    /// <summary>True when both show the same text (a record compares its lists by reference).</summary>
    public bool SameText(PromptPopup? other) =>
        other is not null
        && Title == other.Title
        && Input == other.Input
        && Highlight == other.Highlight
        && Position == other.Position
        && EmptyText == other.EmptyText
        && Warning == other.Warning
        && Hint == other.Hint
        && Lines.SequenceEqual(other.Lines)
        && Details.SequenceEqual(other.Details);
}
