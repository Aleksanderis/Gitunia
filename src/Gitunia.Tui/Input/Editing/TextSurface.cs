namespace Gitunia.Tui.Input.Editing;

/// <summary>What a text editor is drawn in.</summary>
public enum TextSurface
{
    /// <summary>The commit message box; columns are text columns, its padding excluded.</summary>
    MessageBox,

    /// <summary>The frame of a full screen overlay, border included.</summary>
    Overlay,
}
