namespace Gitunia.Tui.Tests.App.Startup;

/// <summary>
/// The palette is global to the process: a shell started by a test keeps the built-in dark scheme, which tests that
/// draw in parallel expect, where <c>theme = auto</c> without an answering terminal would choose the 16 named colours.
/// </summary>
internal static class FixedThemeConfig
{
    /// <summary>
    /// The text of the file. A test that hands the running shell a config snapshot uses it too: the shell applies a
    /// snapshot's theme to the palette.
    /// </summary>
    public static string Content(string options = "") => $$"""{ "theme": "dark"{{options}} }""";

    public static void Write(string configDirectory, string options = "")
    {
        Directory.CreateDirectory(configDirectory);
        File.WriteAllText(Path.Combine(configDirectory, "config.json"), Content(options));
    }
}
