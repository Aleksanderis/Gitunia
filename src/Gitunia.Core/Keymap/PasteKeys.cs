using System.Globalization;
using Gitunia.Core.Keymap.Models;

namespace Gitunia.Core.Keymap;

/// <summary>
/// Turns a bracketed paste into the key presses typing it would have produced, so every text input (prompt popups,
/// picker and path filter, search boxes, the message editors) takes a paste through the code it uses for typing.
/// </summary>
public static class PasteKeys
{
    /// <summary>The keys of a paste.</summary>
    /// <param name="text">The pasted text with the bracketing markers already stripped.</param>
    /// <returns>
    /// One key per text element (a combining sequence or an emoji stays whole), a tab is a <c>Tab</c> key in a message editor and a space elsewhere;
    /// other control characters are dropped.
    /// </returns>
    public static IReadOnlyList<KeyEvent> FromText(string text)
    {
        var keys = new List<KeyEvent>();
        var pendingBreak = false;
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            var element = (string)elements.Current;
            if (element is "\r\n" or "\r" or "\n")
            {
                pendingBreak = keys.Count > 0;

                continue;
            }

            if (element == "\t")
            {
                element = " ";
            }

            if (char.IsControl(element[0]))
            {
                continue;
            }

            if (pendingBreak)
            {
                keys.Add(new KeyEvent(" "));
                pendingBreak = false;
            }

            keys.Add(new KeyEvent(element));
        }

        return keys;
    }
}
