namespace Gitunia.Tui.Rendering.Overlays;

/// <summary>A place in the reword box: a frame cell, or a line and column of the message.</summary>
/// <param name="Line">The line.</param>
/// <param name="Column">The column.</param>
/// <param name="Top">The first line of the message the box shows.</param>
public readonly record struct RebaseTextPlace(int Line, int Column, int Top);
