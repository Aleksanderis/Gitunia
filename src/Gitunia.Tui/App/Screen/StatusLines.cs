using Gitunia.Core.Editing;
using Gitunia.Core.Hints;
using Gitunia.Tui.App.Overlays;
using Gitunia.Tui.App.Panes;
using Gitunia.Tui.Input;

namespace Gitunia.Tui.App.Screen;

/// <summary>The extra lines of the status bar: the key hints, the prompt that has no popup and the repeat mode.</summary>
/// <param name="Hints">The key hints.</param>
/// <param name="Prompts">The prompts, whose status line shows while they are open.</param>
/// <param name="Popups">The prompt shown on the status bar when the screen is too small for its popup.</param>
/// <param name="Repeat">The sticky repeat mode.</param>
public sealed record StatusLines(StatusHints Hints, PromptDisplays Prompts, PopupFrames Popups, RepeatController Repeat)
{
    /// <summary>The line of the open prompt, else the popup's fallback.</summary>
    public PromptLine SearchLine()
    {
        var line = Prompts.StatusLine();

        return !line.IsEmpty ? line : Popups.PopupFallbackLine();
    }

    /// <summary>The key hints to show now.</summary>
    /// <param name="isResolveOnScreen">The yellow row shows the way to resolve.</param>
    public IReadOnlyList<KeyHint> CurrentHints(bool isResolveOnScreen) => Hints.Current(isResolveOnScreen);
}
