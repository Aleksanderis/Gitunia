namespace Gitunia.Tui.Views.Theme;

/// <summary>How far each tint of a scheme built from the terminal's colours stands out, as a contrast on the page.</summary>
/// <param name="Selection">The focused selection bar.</param>
/// <param name="Dim">The selection of a pane without focus.</param>
/// <param name="Group">The cursor's change group.</param>
/// <param name="Bar">The tab row and the status bar.</param>
/// <param name="Button">An inactive tab.</param>
public sealed record TintRatios(double Selection, double Dim, double Group, double Bar, double Button);
