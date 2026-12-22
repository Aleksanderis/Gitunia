using System.Collections.Immutable;
using Gitunia.Core.Keymap;
using Gitunia.Core.Overlays;
using Gitunia.Core.Text;

namespace Gitunia.Core.Prompts;

/// <summary>Draws an <see cref="OpenPrompt"/> as the shared prompt popup.</summary>
public static class OpenPromptPopup
{
    /// <summary>The popup for an open prompt: a text field, or a field with the candidate list under it.</summary>
    public static PromptPopup Of(OpenPrompt prompt)
    {
        if (prompt.KeyChoices is { } choices && choices.Any(choice => choice.Key == KeyNames.Enter))
        {
            return Dialog(prompt, choices);
        }

        if (prompt.KeyChoices is { } keys)
        {
            return PromptPopup.ForChoice(
                prompt.Title,
                prompt.Context,
                [.. keys.Select(Row)]);
        }

        if (prompt.Picker is not { } picker)
        {
            return PromptPopup.ForText(prompt.Title, prompt.Context, prompt.Field, prompt.AcceptLabel);
        }

        if (prompt.ListOnly)
        {
            return ListPopup(prompt, picker);
        }

        return PromptPopup.ForFilter(
            prompt.Title,
            prompt.Context,
            prompt.Field,
            picker.Rows(),
            prompt.AcceptLabel,
            picker.Candidates.Length > 1);
    }

    // A dialog that Enter answers: every key is in the footer, the Enter one first.
    private static PromptPopup Dialog(OpenPrompt prompt, ImmutableArray<PromptKeyChoice> choices)
    {
        var others = choices.Where(choice => choice.Key != KeyNames.Enter).ToList();
        var hints = others.Select((choice, index) => new PromptHint(choice.Key, choice.Text, Row: index));

        return PromptPopup.ForDialog(
            prompt.Title,
            prompt.Context,
            prompt.Warning,
            [
                PromptPopup.Accept(choices.First(choice => choice.Key == KeyNames.Enter).Text),
                .. hints,
                PromptPopup.Dismiss(prompt.CancelLabel ?? HintVerb.Cancel),
            ]);
    }

    private static string Row(PromptKeyChoice choice) => $"{choice.Key}  {choice.Text}";

    private static PromptPopup ListPopup(OpenPrompt prompt, PromptPicker picker)
    {
        var window = picker.Rows();

        return new PromptPopup(
            prompt.Title,
            [prompt.Context],
            null,
            window.Rows,
            [
                PromptPopup.Accept(prompt.AcceptLabel),
                new(
                    "j/k/h/l/↓/↑/←/→",
                    HintVerb.Move,
                    [
                        ActionIds.ListDown,
                        ActionIds.ListUp,
                        ActionIds.ListUp,
                        ActionIds.ListDown,
                        ActionIds.ListDown,
                        ActionIds.ListUp,
                        ActionIds.ListUp,
                        ActionIds.ListDown,
                    ]),
                new("Esc", HintVerb.Cancel, [ActionIds.Cancel]),
            ],
            Highlight: window.Highlight,
            Position: window.Position,
            EmptyText: window.EmptyText);
    }
}
