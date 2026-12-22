using Gitunia.Core.Hints;

namespace Gitunia.Tui.Rendering.Styling;

/// <summary>A bar row as <see cref="BarRow"/> drew it.</summary>
/// <param name="Line">The whole row.</param>
/// <param name="Hints">The hints that fit, left to right.</param>
/// <param name="Spans">The columns each of them took.</param>
public sealed record BarRowLine(StyledLine Line, IReadOnlyList<KeyHint> Hints, IReadOnlyList<HintSpan> Spans);
