namespace Gitunia.Core.Config.Models;

/// <summary>
/// How strongly <c>theme = auto</c> separates its colours from the background (the <c>contrast</c> option).
/// </summary>
public enum ContrastLevel
{
    /// <summary>The terminal's colours as it reports them; only a practically invisible one is moved.</summary>
    Terminal,

    /// <summary>Every text colour reads at 4.5:1 or better.</summary>
    Readable,

    /// <summary>Every text colour reads at about 7:1 or better.</summary>
    High,
}
