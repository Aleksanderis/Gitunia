namespace Gitunia.Tui.Input;

/// <summary>Runs work on the UI thread after a while.</summary>
public interface IUiDelay
{
    /// <summary>Runs the work once, after the delay.</summary>
    /// <param name="delay">How long to wait.</param>
    /// <param name="work">The work.</param>
    void RunAfter(TimeSpan delay, Action work);
}
