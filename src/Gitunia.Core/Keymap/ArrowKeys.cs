using Gitunia.Core.Keymap.Models;

namespace Gitunia.Core.Keymap;

/// <summary>
/// The arrow twins of the vim direction keys (#1587): every binding on <c>h</c> <c>j</c> <c>k</c> <c>l</c> (bare, with
/// Ctrl or Alt, or ending a chord other than a <c>&lt;space&gt;</c> one) has the same binding on the arrow key, and wherever the keys are shown the pair
/// reads as one entry, <c>j/↓</c> or <c>Ctrl-h/←</c>.
/// </summary>
public static class ArrowKeys
{
    /// <summary>Between the alternatives of one key entry.</summary>
    public const string Separator = "/";

    /// <summary>The arrow key twin of a key, null when the key is not one of <c>h j k l</c>.</summary>
    /// <param name="key">The key press.</param>
    public static KeyEvent? TwinOf(KeyEvent key)
    {
        var arrow = key.Name switch
        {
            "h" => KeyNames.Left,
            "j" => KeyNames.Down,
            "k" => KeyNames.Up,
            "l" => KeyNames.Right,
            _ => null,
        };

        return arrow is null ? null : key with { Name = arrow };
    }

    /// <summary>The sequence with its last key replaced by the arrow twin, null when it does not end in one.</summary>
    /// <param name="sequence">The keys of a binding.</param>
    public static KeySequence? TwinOf(KeySequence sequence)
    {
        if (sequence.Length == 0 || TwinOf(sequence.Keys[^1]) is not { } twin)
        {
            return null;
        }

        return new KeySequence([.. sequence.Keys.Take(sequence.Length - 1), twin]);
    }

    /// <summary>The arrow sign of a named arrow key (<c>Down</c> is <c>↓</c>), null for any other key.</summary>
    /// <param name="name">The key name.</param>
    public static string? SignOf(string name) => name switch
    {
        KeyNames.Left => "←",
        KeyNames.Down => "↓",
        KeyNames.Up => "↑",
        KeyNames.Right => "→",
        _ => null,
    };

    /// <summary>
    /// The keys of one action as they are shown, in order: a key and its arrow twin are one entry (<c>j/↓</c>,
    /// <c>Ctrl-w h/←</c>), any other key stands for itself.
    /// </summary>
    /// <param name="sequences">The sequences bound to the action.</param>
    public static List<string> Display(IEnumerable<KeySequence> sequences)
    {
        var all = sequences.Distinct().ToList();
        var paired = all
            .Select(TwinOf)
            .Where(twin => twin is not null && all.Contains(twin))
            .Select(twin => twin!)
            .ToHashSet();

        return [.. all.Where(sequence => !paired.Contains(sequence)).Select(sequence => Entry(sequence, paired))];
    }

    /// <summary>
    /// <paramref name="keys"/> with the arrow signs spelled as key names, for filtering by typed text.
    /// </summary>
    /// <param name="keys">Shown key text.</param>
    public static string Spelled(string keys) => keys
        .Replace("←", KeyNames.Left, StringComparison.Ordinal)
        .Replace("↓", KeyNames.Down, StringComparison.Ordinal)
        .Replace("↑", KeyNames.Up, StringComparison.Ordinal)
        .Replace("→", KeyNames.Right, StringComparison.Ordinal);

    private static string Entry(KeySequence sequence, HashSet<KeySequence> paired)
    {
        var shown = KeyFormatter.Display(sequence);
        if (TwinOf(sequence) is not { } twin || !paired.Contains(twin))
        {
            return shown;
        }

        return $"{shown}{Separator}{SignOf(twin.Keys[^1].Name)}";
    }
}
