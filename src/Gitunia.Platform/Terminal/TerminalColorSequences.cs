using System.Text;

namespace Gitunia.Platform.Terminal;

/// <summary>The sequences that ask a terminal for its colours and for reports of a theme change.</summary>
public static class TerminalColorSequences
{
    /// <summary>Turns on the report of a colour scheme change (DEC mode 2031).</summary>
    public const string EnableSchemeReports = "\u001b[?2031h";

    /// <summary>Turns the reports off again.</summary>
    public const string DisableSchemeReports = "\u001b[?2031l";

    /// <summary>How a report of mode 2031 starts (<c>CSI ? 997 ; Ps n</c>).</summary>
    public const string SchemeReportPrefix = "\u001b[?997;";

    /// <summary>Asks for the foreground, the background and the 16 palette colours.</summary>
    public static string Query { get; } = BuildQuery();

    private static string BuildQuery()
    {
        var builder = new StringBuilder("\u001b]10;?\u001b\\\u001b]11;?\u001b\\");
        for (var index = 0; index < TerminalColors.AnsiCount; index++)
        {
            builder.Append("\u001b]4;").Append(index).Append(";?\u001b\\");
        }

        return builder.ToString();
    }
}
