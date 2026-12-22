namespace Gitunia.Core.Editing;

/// <summary>A Normal mode selection of a text editor.</summary>
public enum TextVisual
{
    /// <summary>No selection (typing selects between characters instead).</summary>
    None,

    /// <summary><c>v</c>: characters, the one under the cursor included.</summary>
    Characters,

    /// <summary><c>V</c>: whole lines.</summary>
    Lines,
}
