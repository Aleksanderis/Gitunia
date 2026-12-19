using System.Diagnostics;
using System.Text;

namespace Gitunia.Platform;

/// <summary>
/// Reads the answers to the colour queries that were followed by a DA1 query (<c>ESC [ c</c>). Every terminal answers
/// DA1, and answers come in order, so the DA1 reply (<c>ESC [ ? ... c</c>) marks the end: a terminal that ignores the
/// colour queries is detected as soon as it answers DA1 instead of by the timeout, and no late answer is left to reach
/// the UI as keystrokes.
/// </summary>
/// <param name="keyAvailable">Whether a key can be read without blocking.</param>
/// <param name="readKey">Reads the next key as a character.</param>
public sealed class TerminalAnswerReader(Func<bool> keyAvailable, Func<char> readKey)
{
    private const string DeviceAttributesStart = "[?";
    private const char DeviceAttributesEnd = 'c';
    private const char ParameterSeparator = ';';
    private const int MaxLength = 2048;

    /// <summary>
    /// Reads until the DA1 reply, or until the timeout. Returns the text that came before the end of the DA1 reply,
    /// null when nothing came. A colour's hex digits contain <c>c</c> too, so only a <c>c</c> that closes
    /// <c>[?</c> and its parameters ends the read.
    /// </summary>
    /// <param name="timeout">How long to wait for the DA1 reply.</param>
    public string? Read(TimeSpan timeout)
    {
        var builder = new StringBuilder();
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < timeout && builder.Length < MaxLength)
        {
            if (!keyAvailable())
            {
                Thread.Sleep(1);
                continue;
            }

            var character = readKey();
            if (character == DeviceAttributesEnd && EndsInDeviceAttributes(builder))
            {
                break;
            }

            builder.Append(character);
        }

        return builder.Length > 0 ? builder.ToString() : null;
    }

    private static bool EndsInDeviceAttributes(StringBuilder builder)
    {
        var index = builder.Length - 1;
        while (index >= 0 && (char.IsAsciiDigit(builder[index]) || builder[index] == ParameterSeparator))
        {
            index--;
        }

        var start = index - DeviceAttributesStart.Length + 1;

        return start >= 0
            && builder[start] == DeviceAttributesStart[0]
            && builder[start + 1] == DeviceAttributesStart[1];
    }
}
