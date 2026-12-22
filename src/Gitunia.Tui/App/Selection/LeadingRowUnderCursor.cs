using Gitunia.Core.Graph;
using Gitunia.Tui.Views.Lists;

namespace Gitunia.Tui.App.Selection;

/// <summary>The row above the commits the graph cursor is on.</summary>
/// <param name="Source">The graph rows.</param>
/// <param name="Kind">Which row.</param>
public sealed record LeadingRowUnderCursor(GraphListSource Source, LeadingRowKind Kind);
