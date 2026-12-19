using System.Collections.Immutable;
using System.Globalization;

namespace Gitunia.Platform.Terminal;

/// <summary>
/// Collects the replies to the colour queries (<c>OSC 10</c> foreground, <c>OSC 11</c> background, <c>OSC 4;n</c>
/// palette), each <c>rgb:RRRR/GGGG/BBBB</c> with 1 to 4 hex digits per channel, optionally <c>rgba:</c>. The escape
/// that frames a reply is not needed: <c>Console.ReadKey</c> swallows it.
/// </summary>
public sealed class TerminalColorReplies
{
    private const string ForegroundCode = "]10;";
    private const string BackgroundCode = "]11;";
    private const string PaletteCode = "]4;";
    private const string Rgb = "rgb:";
    private const string Rgba = "rgba:";
    private const char ChannelSeparator = '/';
    private const char CodeSeparator = ';';
    private const char Escape = '\u001b';
    private const char Bell = '\u0007';
    private const char Backslash = '\\';
    private const int MaxChannelDigits = 4;
    private const int ChannelCount = 3;

    private readonly int?[] _ansi = new int?[TerminalColors.AnsiCount];
    private int? _foreground;

    /// <summary>The background, null until its reply was added.</summary>
    public int? Background { get; private set; }

    /// <summary>All the colours, null until every one of them was added.</summary>
    public TerminalColors? Colors
    {
        get
        {
            if (_foreground is not { } foreground || Background is not { } background || _ansi.Contains(null))
            {
                return null;
            }

            return new TerminalColors(foreground, background, [.. _ansi.Select(color => color.GetValueOrDefault())]);
        }
    }

    /// <summary>Takes every complete reply in <paramref name="text"/>; anything else is ignored.</summary>
    /// <param name="text">One reply, or several one after the other.</param>
    public void Add(string text)
    {
        for (var start = text.IndexOf(']'); start >= 0; start = text.IndexOf(']', start + 1))
        {
            AddReply(text.AsSpan(start));
        }
    }

    private void AddReply(ReadOnlySpan<char> reply)
    {
        if (reply.StartsWith(ForegroundCode))
        {
            _foreground = ParseColor(reply[ForegroundCode.Length..]) ?? _foreground;
        }
        else if (reply.StartsWith(BackgroundCode))
        {
            Background = ParseColor(reply[BackgroundCode.Length..]) ?? Background;
        }
        else if (reply.StartsWith(PaletteCode))
        {
            AddPaletteReply(reply[PaletteCode.Length..]);
        }
    }

    private void AddPaletteReply(ReadOnlySpan<char> reply)
    {
        var end = reply.IndexOf(CodeSeparator);
        if (end < 0
            || !int.TryParse(reply[..end], NumberStyles.None, CultureInfo.InvariantCulture, out var index)
            || index >= TerminalColors.AnsiCount)
        {
            return;
        }

        _ansi[index] = ParseColor(reply[(end + 1)..]) ?? _ansi[index];
    }

    // "rgb:" and three channels, then the terminator: without it the last channel may be cut short.
    private static int? ParseColor(ReadOnlySpan<char> text)
    {
        var channels = 0;
        if (text.StartsWith(Rgb))
        {
            text = text[Rgb.Length..];
        }
        else if (text.StartsWith(Rgba))
        {
            text = text[Rgba.Length..];
        }
        else
        {
            return null;
        }

        var color = 0;
        while (channels < ChannelCount)
        {
            var digits = 0;
            while (digits < text.Length && char.IsAsciiHexDigit(text[digits]))
            {
                digits++;
            }

            if (digits is 0 or > MaxChannelDigits || digits == text.Length || !EndsChannel(text[digits], channels))
            {
                return null;
            }

            var value = int.Parse(text[..digits], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            var maximum = (1 << (4 * digits)) - 1;
            color = (color << 8) | (int)Math.Round(value * 255.0 / maximum);
            text = text[(digits + 1)..];
            channels++;
        }

        return color;
    }

    // The last channel is followed by the string terminator, or by the separator before an alpha channel.
    private static bool EndsChannel(char character, int channel)
    {
        if (channel < ChannelCount - 1)
        {
            return character == ChannelSeparator;
        }

        return character is ChannelSeparator or Escape or Bell or Backslash;
    }
}
