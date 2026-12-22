namespace Gitunia.Core.Hints;

/// <summary>
/// Takes the key text of a hint apart: slash-separated alternatives (<c>Ctrl-d/u</c>), and the joined form of the four
/// direction keys (<c>Ctrl-hjkl/←↓↑→</c>), where every letter and arrow is a key of its own.
/// </summary>
public static class HintKeys
{
    private const char Alternative = '/';
    private const string Control = "Ctrl-";
    private const string Letters = "hjkl";
    private const string Arrows = "←↓↑→";

    /// <summary>The keys of <paramref name="keys"/> in the order they are shown.</summary>
    /// <param name="keys">The key text of a hint.</param>
    public static IReadOnlyList<HintKeyPart> Split(string keys)
    {
        var parts = new List<HintKeyPart>();
        if (keys.Length == 1)
        {
            parts.Add(new HintKeyPart(keys, 0));

            return parts;
        }

        var start = 0;
        foreach (var segment in keys.Split(Alternative))
        {
            AddSegment(parts, segment, start);
            start += segment.Length + 1;
        }

        return parts;
    }

    private static void AddSegment(List<HintKeyPart> parts, string segment, int start)
    {
        var prefix = segment.StartsWith(Control, StringComparison.Ordinal) ? Control.Length : 0;
        var rest = segment[prefix..];
        var isJoined = rest.Length > 1
            && ((prefix > 0 && rest.All(Letters.Contains)) || (prefix == 0 && rest.All(Arrows.Contains)));
        if (!isJoined)
        {
            parts.Add(new HintKeyPart(segment, start));

            return;
        }

        parts.Add(new HintKeyPart(segment[..(prefix + 1)], start));
        for (var index = prefix + 1; index < segment.Length; index++)
        {
            parts.Add(new HintKeyPart(segment[index].ToString(), start + index));
        }
    }
}
