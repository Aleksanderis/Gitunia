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
    /// Whether the terminal can be asked: interactive and <c>TERM</c> not <c>dumb</c> or <c>linux</c>. On Windows it has to
    /// be Windows Terminal (conhost gives no reliable answer), which sets no <c>TERM</c>; elsewhere <c>TERM</c> has to
    /// be set.
    /// </summary>
    /// <param name="interactive">Input and output are a terminal.</param>
    /// <param name="term">The <c>TERM</c> value, null when unset.</param>
    /// <param name="isWindows">The process runs on Windows.</param>
    /// <param name="isWindowsTerminal">The terminal is Windows Terminal.</param>
    public static bool IsSupported(bool interactive, string? term, bool isWindows, bool isWindowsTerminal)
    {
        if (!interactive || term is "dumb" or "linux")
        {
            return false;
        }

        return isWindows ? isWindowsTerminal : term is not null;
    }

    /// <summary>
    /// Queries the terminal on the console; call only when <see cref="IsSupported"/>. Returns null when it answers
    /// nothing. On Windows the console takes and delivers escape sequences for the time of the query only.
    /// </summary>
    /// <param name="timeout">How long to wait for the answer.</param>
    public static TerminalColorAnswer? Query(TimeSpan timeout)
    {
        var modes = new TerminalModes();
        try
        {
            if (OperatingSystem.IsWindows())
            {
                // Without these the query is printed instead of answered, and the replies never arrive as input.
                modes.Capture();
                modes.EnableVirtualTerminal();
            }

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
        finally
        {
            // Nothing was captured outside Windows, where .NET owns the tty settings while it reads.
            modes.Restore();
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
