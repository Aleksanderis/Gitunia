using System.Globalization;
using Gitunia.Core.Editing;

namespace Gitunia.Core.Diff;

/// <summary>A search inside one diff document.</summary>
/// <param name="Phase">None, typing or accepted.</param>
/// <param name="Field">The query typed so far and its caret (used while typing).</param>
/// <param name="Matches">Ascending rows whose text contains the query; empty for an empty query.</param>
/// <param name="Notice">A short remark such as "No match", empty when none.</param>
public sealed record DiffSearchState(DiffSearchPhase Phase, TextField Field, IReadOnlyList<int> Matches, string Notice)
{
    /// <summary>The query typed so far.</summary>
    public string Text => Field.Text;

    public static DiffSearchState Idle { get; } = new(DiffSearchPhase.None, string.Empty, [], string.Empty);

    /// <summary>The query is shown and highlighted (typing or accepted).</summary>
    public bool IsOpen => Phase != DiffSearchPhase.None;

    /// <summary>The text to highlight in rows, null when no search is open or the query is empty.</summary>
    public string? Highlight => IsOpen && Text.Length > 0 ? Text : null;

    /// <summary>The status bar line: <c>/text  3/17</c> with the caret in the text while typing; empty when idle.</summary>
    /// <param name="row">The selected row, to tell which match the cursor is on.</param>
    public PromptLine Describe(int row)
    {
        if (!IsOpen)
        {
            return PromptLine.Empty;
        }

        var position = Matches.Count == 0 ? "0" : PositionOf(row);
        var suffix = $"  {position}/{Matches.Count}";
        var field = new PromptLine("/", Text, Suffix: suffix);
        if (Phase == DiffSearchPhase.Editing)
        {
            field = PromptLine.Editing("/", Field, suffix);
        }

        return Notice.Length > 0 ? field.WithSuffix($"  {Notice}") : field;
    }

    private string PositionOf(int row)
    {
        for (var index = 0; index < Matches.Count; index++)
        {
            if (Matches[index] == row)
            {
                return (index + 1).ToString(CultureInfo.InvariantCulture);
            }
        }

        return "-";
    }
}
