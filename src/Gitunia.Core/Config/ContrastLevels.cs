using Gitunia.Core.Config.Models;

namespace Gitunia.Core.Config;

/// <summary>The names of the contrast levels, as written in the file and listed in the settings screen.</summary>
public static class ContrastLevels
{
    /// <summary>The name of <see cref="ContrastLevel.Terminal"/>.</summary>
    public const string TerminalName = "terminal";

    /// <summary>The name of <see cref="ContrastLevel.Readable"/>.</summary>
    public const string ReadableName = "readable";

    /// <summary>The name of <see cref="ContrastLevel.High"/>.</summary>
    public const string HighName = "high";

    /// <summary>The names, weakest first.</summary>
    public static IReadOnlyList<string> Names { get; } = [TerminalName, ReadableName, HighName];

    /// <summary>The name of a level.</summary>
    /// <param name="level">The level.</param>
    public static string NameOf(ContrastLevel level) => level switch
    {
        ContrastLevel.Readable => ReadableName,
        ContrastLevel.High => HighName,
        _ => TerminalName,
    };

    /// <summary>The level of a name, ignoring case.</summary>
    /// <param name="text">The name, or null.</param>
    /// <param name="level">The level, terminal when the name is unknown.</param>
    /// <returns>True when the name is one of <see cref="Names"/>.</returns>
    public static bool TryParse(string? text, out ContrastLevel level)
    {
        level = ContrastLevel.Terminal;
        foreach (var candidate in Enum.GetValues<ContrastLevel>())
        {
            if (string.Equals(text, NameOf(candidate), StringComparison.OrdinalIgnoreCase))
            {
                level = candidate;

                return true;
            }
        }

        return false;
    }
}
