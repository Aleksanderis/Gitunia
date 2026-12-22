using System.Collections.Immutable;
using Gitunia.Core.Editing;
using Gitunia.Core.Effects;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Overlays;
using Gitunia.Core.Shell;
using Gitunia.Core.Status;
using Gitunia.Core.Text;

namespace Gitunia.Core.Prompts;

/// <summary>
/// The one prompt model as pure transitions <c>(ShellState, PromptCommand) -> ShellUpdate</c>: a prompt opens, takes
/// typed keys (text editing, picker moves and filtering), is accepted (its result command is reduced right after, in
/// <see cref="ShellUpdate.Next"/>) or cancelled. What a prompt means is the feature's result command; nothing here knows
/// a feature.
/// </summary>
public static class PromptReducer
{
    private static readonly string TooSmallNotice =
        $"The screen is too small to ask: {UiTexts.NothingWas("discarded")}";

    /// <summary>Applies a command to the prompt in the shell state.</summary>
    public static ShellUpdate Reduce(ShellState state, PromptCommand command) => command switch
    {
        PromptAcceptedCommand => Accept(state),
        PromptCancelledCommand => Cancel(state),
        PromptChoiceSelectedCommand selected => ChoiceSelected(state, selected.Index),
        PromptKeyPressedCommand pressed => KeyPressed(state, pressed.Key),
        PromptMovedCommand moved => Moved(state, moved.Step),
        PromptReopenedCommand reopened => Reopen(state, reopened.Reason),
        PromptRequestedCommand requested => Open(state, requested.Request),
        _ => throw new UnhandledCommandException(command),
    };

    private static ShellUpdate Open(ShellState state, PromptRequest request)
    {
        if (state.Prompt is not null)
        {
            return new ShellUpdate(state, []);
        }

        PromptPicker? picker = null;
        if (request.Choices is { } choices)
        {
            picker = PromptPicker.Of(choices, request.NoMatch ?? UiTexts.NoMatch("item"), request.InitialText);
        }

        var prompt = new OpenPrompt(
            request.Title,
            request.Context,
            request.AcceptLabel,
            request.InitialText,
            picker,
            request.OnAccepted,
            request.Owner,
            state.ReturnMode,
            request.ListOnly,
            request.KeyChoices,
            request.CancelLabel,
            request.Warning);
        var opened = (state with { Prompt = prompt, Confirm = null, Output = null }).WithMode(KeyMode.Insert);

        return new ShellUpdate(opened, []);
    }

    private static ShellUpdate KeyPressed(ShellState state, KeyEvent key)
    {
        if (state.Prompt is not { } prompt)
        {
            return new ShellUpdate(state, []);
        }

        var normalized = key.Normalize();
        if (prompt.KeyChoices is { } keys)
        {
            return KeyChosen(state, prompt, keys, normalized);
        }

        if (prompt is { ListOnly: true, Picker: { } picker } && IsLetterMove(normalized, out var step))
        {
            return Replace(state, prompt with { Picker = picker.Moved(step) });
        }

        if (prompt.ListOnly)
        {
            return new ShellUpdate(state, []);
        }

        if (prompt.Field.Apply(key) is not { } edited)
        {
            return new ShellUpdate(state, []);
        }

        return Replace(state, prompt with { Field = edited, Picker = prompt.Picker?.Filtered(edited) });
    }

    private static ShellUpdate Moved(ShellState state, int step)
    {
        if (state.Prompt is not { Picker: { } picker } prompt)
        {
            return new ShellUpdate(state, []);
        }

        return Replace(state, prompt with { Picker = picker.Moved(step) });
    }

    private static ShellUpdate ChoiceSelected(ShellState state, int index)
    {
        if (state.Prompt is not { KeyChoices: { } all } prompt)
        {
            return new ShellUpdate(state, []);
        }

        // The rows of the popup are the options without the Enter one, which is in the footer.
        var keys = all.Where(choice => choice.Key != KeyNames.Enter).ToImmutableArray();
        if (index < 0 || index >= keys.Length)
        {
            return new ShellUpdate(state, []);
        }

        return Chosen(state, prompt, keys[index]);
    }

    // A one-key prompt closes on a listed key and ignores every other, like Enter.
    private static ShellUpdate KeyChosen(
        ShellState state,
        OpenPrompt prompt,
        ImmutableArray<PromptKeyChoice> keys,
        KeyEvent key)
    {
        var listed = keys.FirstOrDefault(choice => choice.Key == key.Name);
        if (key.Modifiers != KeyModifiers.None || listed is not { } chosen)
        {
            return new ShellUpdate(state, []);
        }

        return Chosen(state, prompt, chosen);
    }

    // An answer that loses something needs a dialog the user could read, as a confirm dialog does.
    private static ShellUpdate Chosen(ShellState state, OpenPrompt prompt, PromptKeyChoice chosen)
    {
        if (chosen.IsDestructive && !IsReadable(state, prompt))
        {
            var warning = new PostStatusEffect(TooSmallNotice, StatusSeverity.Warning);

            return new ShellUpdate(Close(state, prompt), [warning]);
        }

        var answer = new PromptAnswer(string.Empty, chosen.Value);

        return new ShellUpdate(Close(state, prompt), [], prompt.OnAccepted.Answered(answer));
    }

    private static bool IsReadable(ShellState state, OpenPrompt prompt)
    {
        var warning = prompt.Warning ?? string.Empty;
        var dialog = new ConfirmPrompt(prompt.Title, prompt.Context.Split('\n'), warning, string.Empty);

        return state.Screen is not { } screen || ConfirmLayout.Fits(dialog, screen.Width, screen.Height);
    }

    private static bool IsLetterMove(KeyEvent key, out int step)
    {
        step = 0;
        if (key.Modifiers != KeyModifiers.None)
        {
            return false;
        }

        step = key.Name switch
        {
            "j" or "l" or KeyNames.Right => 1,
            "k" or "h" or KeyNames.Left => -1,
            _ => 0,
        };

        return step != 0;
    }

    private static ShellUpdate Accept(ShellState state)
    {
        if (state.Prompt is not { } prompt)
        {
            return new ShellUpdate(state, []);
        }

        if (prompt.KeyChoices is { } keys)
        {
            return KeyChosen(state, prompt, keys, new KeyEvent(KeyNames.Enter));
        }

        string? choice = null;
        if (prompt.Picker is { } picker)
        {
            if (!picker.TryGetSelected(out var selected))
            {
                return new ShellUpdate(state, [new PostStatusEffect(picker.NoMatch, StatusSeverity.Warning)]);
            }

            choice = selected.Value;
        }

        var answer = new PromptAnswer(prompt.Text, choice);
        var closed = Close(state, prompt) with { AnsweredPrompt = prompt.Picker is null ? prompt : null };

        return new ShellUpdate(closed, [], prompt.OnAccepted.Answered(answer));
    }

    // The feature rejected the answer: the prompt opens again with the typed text, and the reason is on the status line.
    private static ShellUpdate Reopen(ShellState state, string reason)
    {
        var warning = new PostStatusEffect(reason, StatusSeverity.Warning);
        if (state.Prompt is not null || state.AnsweredPrompt is not { } answered)
        {
            return new ShellUpdate(state, [warning]);
        }

        var prompt = answered with { ReturnMode = state.Mode, Field = TextField.Of(answered.Text) };
        var reopened = (state with { Prompt = prompt, AnsweredPrompt = null }).WithMode(KeyMode.Insert);

        return new ShellUpdate(reopened, [warning]);
    }

    private static ShellUpdate Cancel(ShellState state)
    {
        if (state.Prompt is not { } prompt)
        {
            return new ShellUpdate(state, []);
        }

        return new ShellUpdate(Close(state, prompt), []);
    }

    // A dialog or box open over the prompt keeps the mode it set; it returns to where the prompt was opened from.
    private static ShellState Close(ShellState state, OpenPrompt prompt)
    {
        var closed = state with { Prompt = null };
        if (state.Confirm is { } confirm)
        {
            return closed with { Confirm = confirm with { ReturnMode = prompt.ReturnMode } };
        }

        if (state.Output is { } output)
        {
            return closed with { Output = output with { ReturnMode = prompt.ReturnMode } };
        }

        return closed.WithMode(prompt.ReturnMode);
    }

    private static ShellUpdate Replace(ShellState state, OpenPrompt prompt) =>
        new(state with { Prompt = prompt }, []);
}
