namespace Gitunia.Tui.App.Shell;

/// <summary>What <see cref="TerminalColorFollower"/> needs from the running terminal.</summary>
public interface ITerminalColorPort
{
    /// <summary>Writes an escape sequence to the terminal.</summary>
    /// <param name="sequence">The sequence.</param>
    void Write(string sequence);

    /// <summary>Runs <paramref name="work"/> once on the UI thread after <paramref name="delay"/>.</summary>
    /// <param name="delay">The wait.</param>
    /// <param name="work">What to run.</param>
    void RunAfter(TimeSpan delay, Action work);
}
