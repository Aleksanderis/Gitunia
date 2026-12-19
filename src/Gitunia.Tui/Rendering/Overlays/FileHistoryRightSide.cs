namespace Gitunia.Tui.Rendering.Overlays;

/// <summary>What the scroll keys of the history need of the right side of its frame.</summary>
/// <param name="DetailsOverflow">The lines of the commit details that do not fit above the diff: scrolled through
/// before the diff moves.</param>
/// <param name="DiffRows">The rows the diff has below the details.</param>
public readonly record struct FileHistoryRightSide(int DetailsOverflow, int DiffRows);
