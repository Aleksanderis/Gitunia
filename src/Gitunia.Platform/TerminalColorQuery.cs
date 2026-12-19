using Gitunia.Platform.Terminal;

namespace Gitunia.Platform;

/// <summary>
/// Asks the terminal for its colours before the UI starts. Terminals that support it answer within a few
/// milliseconds; the rest are given a short timeout, so only they pay it.
/// </summary>
public static class TerminalColorQuery
{
    /// <summary>How long a silent terminal is waited for.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// Whether the terminal can be asked: interactive, not Windows (conhost gives no reliable answer, Windows Terminal
    /// is unverified, #1549) and <c>TERM</c> set to something other than <c>dumb</c> or <c>linux</c>.
    /// </summary>
    /// <param name="interactive">Input and output are a terminal.</param>
    /// <param name="term">The <c>TERM</c> value, null when unset.</param>
    public static bool IsSupported(bool interactive, string? term) =>
        interactive && !OperatingSystem.IsWindows() && term is not (null or "dumb" or "linux");

    /// <summary>Queries the terminal on the console. Returns null when it cannot be asked or answers nothing.</summary>
    /// <param name="interactive">Input and output are a terminal.</param>
    /// <param name="term">The <c>TERM</c> value, null when unset.</param>
    /// <param name="timeout">How long to wait for the answer.</param>
    public static TerminalColorAnswer? Query(bool interactive, string? term, TimeSpan timeout)
    {
        if (!IsSupported(interactive, term))
        {
            return null;
        }

        try
        {
            // Reading the keyboard state first makes .NET put the tty in no-echo mode: a reply that arrives before
            // that is echoed onto the screen as ^[]11;rgb:... instead of being read.
            _ = Console.KeyAvailable;

            // The DA1 query behind them (ESC [ c) is answered by every terminal, in order: its reply ends the wait.
            Console.Out.Write($"{TerminalColorSequences.Query}\u001b[c");
            Console.Out.Flush();
            var reader = new TerminalAnswerReader(
                () => Console.KeyAvailable,
                () => Console.ReadKey(intercept: true).KeyChar);
            var response = reader.Read(timeout);

            return response is null ? null : Parse(response);
        }
        catch (Exception)
        {
            // A best-effort probe: whatever goes wrong, startup continues with the COLORFGBG fallback.
            return null;
        }
    }

    /// <summary>Reads the replies in <paramref name="response"/>; null when it holds no background and no full set.</summary>
    /// <param name="response">What the terminal sent, with or without its escape framing.</param>
    public static TerminalColorAnswer? Parse(string response)
    {
        var replies = new TerminalColorReplies();
        replies.Add(response);
        if (replies.Background is not { } background)
        {
            return null;
        }

        return new TerminalColorAnswer(TerminalColors.IsLightColor(background), replies.Colors);
    }
}
