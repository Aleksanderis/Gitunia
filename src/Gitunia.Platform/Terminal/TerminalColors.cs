using System.Collections.Immutable;

namespace Gitunia.Platform.Terminal;

/// <summary>The colours a terminal draws with, each as <c>0xRRGGBB</c>.</summary>
/// <param name="Foreground">The default text colour.</param>
/// <param name="Background">The default background.</param>
/// <param name="Ansi">The 16 palette colours, in ANSI order.</param>
public sealed record TerminalColors(int Foreground, int Background, ImmutableArray<int> Ansi)
{
    /// <summary>The number of palette colours.</summary>
    public const int AnsiCount = 16;

    private const double LightThreshold = 0.5;

    /// <summary>The background is light.</summary>
    public bool IsLight => IsLightColor(Background);

    /// <summary>A weighted luminance of the encoded channels: a "light or dark" heuristic, not a colour-science value.</summary>
    /// <param name="color">The colour, <c>0xRRGGBB</c>.</param>
    public static bool IsLightColor(int color)
    {
        var red = (color >> 16 & 0xff) / 255.0;
        var green = (color >> 8 & 0xff) / 255.0;
        var blue = (color & 0xff) / 255.0;

        return (0.2126 * red) + (0.7152 * green) + (0.0722 * blue) > LightThreshold;
    }

    /// <inheritdoc />
    public bool Equals(TerminalColors? other) =>
        other is not null
        && Foreground == other.Foreground
        && Background == other.Background
        && Ansi.AsSpan().SequenceEqual(other.Ansi.AsSpan());

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Foreground, Background, Ansi.Length);
}
