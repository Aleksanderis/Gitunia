using Gitunia.Core.Updates;
using Gitunia.Tui.Rendering.Styling;

namespace Gitunia.Tui.Rendering.Screen;

/// <summary>
/// The update hint (#1292) after the message on the status bar, in the longest of its forms that fits whole in the
/// room left there: the version and the command, the version alone, nothing. Pure.
/// </summary>
public static class UpdateHintText
{
    /// <summary>The blank column on each side of the hint.</summary>
    public const int Margin = 1;

    /// <summary>The text to draw in <paramref name="room"/> columns, empty when no form fits whole.</summary>
    /// <param name="notice">The newer release.</param>
    /// <param name="room">Columns left for the hint and its margins.</param>
    public static string For(UpdateNotice notice, int room)
    {
        string[] forms = [$"Gitunia {notice.Version} available: {notice.Command}", $"Gitunia {notice.Version} available"];
        foreach (var text in forms)
        {
            if (TextWidth.Of(text) + (2 * Margin) <= room)
            {
                return text;
            }
        }

        return string.Empty;
    }
}
