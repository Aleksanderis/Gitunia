using Gitunia.Core.Config.Models;
using Gitunia.Platform.Terminal;
using Gitunia.Tui.App.Config;

namespace Gitunia.Tui.App.Shell;

/// <summary>
/// Follows the terminal's colours while the UI runs, for <c>theme = auto</c>: asks again after a colour scheme report
/// or a focus-in and applies the answer when all of it arrived and differs. From a multiplexer an answer with the old
/// foreground and background and a new palette is not applied; the previous page is painted instead. UI thread only.
/// </summary>
/// <param name="config">The theme on screen and the colours last seen.</param>
/// <param name="port">Writes the queries and times them.</param>
public sealed class TerminalColorFollower(LiveConfig config, ITerminalColorPort port)
{
    /// <summary>How long after the last trigger the query is sent: a theme switch often reports more than once.</summary>
    public static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(100);

    /// <summary>How long an incomplete set of replies is waited for before it is dropped.</summary>
    public static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(1);

    private TerminalColorReplies? _replies;
    private int _requests;
    private bool _asksAgain;

    /// <summary>The terminal's colours changed; the palette has to be rebuilt.</summary>
    public event Action? Changed;

    /// <summary>Asks the terminal for its colours again, shortly; nothing unless the theme follows the terminal.</summary>
    public void Request()
    {
        if (!config.CanQueryColors || config.Theme != ThemeChoice.Auto)
        {
            return;
        }

        var request = ++_requests;
        port.RunAfter(Debounce, () => Send(request));
    }

    /// <summary>
    /// The window gained focus. A terminal that never gave its colours is not asked: it would not answer now either,
    /// and a slow one types its late replies as keys.
    /// </summary>
    public void FocusGained()
    {
        if (config.TerminalColors is not null)
        {
            Request();
        }
    }

    /// <summary>
    /// The application started again after a tool had the terminal: an outstanding query and its timers are gone, and
    /// the theme may have changed meanwhile.
    /// </summary>
    public void Restart()
    {
        _replies = null;
        _asksAgain = false;
        Request();
    }

    /// <summary>An escape sequence the toolkit did not use: a colour scheme report or a reply to a query.</summary>
    /// <param name="sequence">The whole sequence.</param>
    public void Receive(string sequence)
    {
        // The report's light or dark value follows the desktop's scheme, not the background: it only says "ask again".
        if (sequence.StartsWith(TerminalColorSequences.SchemeReportPrefix, StringComparison.Ordinal))
        {
            Request();

            return;
        }

        if (_replies is null)
        {
            return;
        }

        _replies.Add(sequence);
        if (_replies.Colors is not { } colors)
        {
            return;
        }

        _replies = null;
        Apply(colors);
        AskAgainIfTriggered();
    }

    private void Send(int request)
    {
        if (request != _requests)
        {
            return;
        }

        // A reply does not say which query it answers, so there is one query at a time: a slow terminal would
        // otherwise complete the new set with the old colours.
        if (_replies is not null)
        {
            _asksAgain = true;

            return;
        }

        var replies = new TerminalColorReplies();
        _replies = replies;
        port.Write(TerminalColorSequences.Query);
        port.RunAfter(ReplyTimeout, () => Drop(replies));
    }

    private void Drop(TerminalColorReplies replies)
    {
        if (!ReferenceEquals(_replies, replies))
        {
            return;
        }

        _replies = null;
        AskAgainIfTriggered();
    }

    private void Apply(TerminalColors colors)
    {
        // A stale answer keeps the previous colours, page included: the terminal's own page is already the new one.
        var paintsPage = IsStale(colors);
        var next = paintsPage ? config.TerminalColors : colors;
        if (paintsPage == config.PaintsTerminalPage && Equals(next, config.TerminalColors))
        {
            return;
        }

        config.ChangePaintsTerminalPage(paintsPage);
        config.ChangeTerminalColors(next);
        Changed?.Invoke();
    }

    // Tmux without reports of the outer terminal answers the old foreground and background with the new palette
    // (#1550): the previous colours stay until both halves can be new.
    private bool IsStale(TerminalColors colors) =>
        config.Capabilities.CachesColors
        && config.TerminalColors is { } previous
        && !colors.Equals(previous)
        && colors.Foreground == previous.Foreground
        && colors.Background == previous.Background;

    private void AskAgainIfTriggered()
    {
        if (!_asksAgain)
        {
            return;
        }

        _asksAgain = false;
        Request();
    }
}
