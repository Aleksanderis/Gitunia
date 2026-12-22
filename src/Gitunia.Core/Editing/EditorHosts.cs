namespace Gitunia.Core.Editing;

/// <summary>
/// What Esc does with the typed text in each host that can leave a box, in one place. Esc keeps the text everywhere
/// (decision 2 of the UI consistency plan).
/// </summary>
public static class EditorHosts
{
    /// <summary>The message of a reword in the interactive rebase.</summary>
    public static EditorHostPolicy Reword { get; } = new(DraftPolicy.Keep);

    /// <summary>The one-line input of the settings screen (a number or a folder path).</summary>
    public static EditorHostPolicy SettingsInput { get; } = new(DraftPolicy.Keep);
}
