namespace Gitunia.Tui.App.Overlays;

/// <summary>What the status bar needs to know of the overlay frame on screen.</summary>
public sealed class ShownFrame
{
    /// <summary>The frame draws its own keys.</summary>
    public bool ListsKeys { get; set; }
}
