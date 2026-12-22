using Gitunia.Platform.Clipboard;
using Gitunia.Platform.Terminal;

namespace Gitunia.Platform;

/// <summary>Terminal colour depth, detected from the environment.</summary>
public enum ColorDepth
{
    None,
    Ansi16,
    Ansi256,
    TrueColor,
}

/// <summary>What the attached terminal can do. Detected, never assumed.</summary>
/// <param name="IsInteractive">Input and output are a terminal.</param>
/// <param name="Color">The colour depth.</param>
/// <param name="Unicode">The terminal can show box-drawing and similar characters.</param>
/// <param name="IsLightBackground">
/// The terminal reports a light background (<c>COLORFGBG</c>, replaced by the terminal's own answer when it gives one);
/// false for dark and for unknown.
/// </param>
/// <param name="IsClassicConsole">
/// A Windows terminal that does not set <c>WT_SESSION</c>, in practice the classic console host (conhost): its default font has no Powerline or Nerd Font glyphs
/// and its dark blue is hard to read. Always false off Windows.
/// </param>
/// <param name="CachesColors">
/// The terminal is a multiplexer (tmux or screen) that can answer the foreground and background from a cache: after a
/// theme change they may still be the old ones while the palette is already new.
/// </param>
public sealed record ConsoleCapabilities(
    bool IsInteractive, ColorDepth Color, bool Unicode, bool IsLightBackground = false, bool IsClassicConsole = false,
    bool CachesColors = false);

/// <summary>
/// The only place OS-specific behaviour lives. Every member has an implementation
/// (or an explicit "unsupported" result) for each supported OS.
/// </summary>
public interface IPlatform
{
    /// <summary>Directory for user configuration (keys, theme).</summary>
    string ConfigDirectory { get; }

    /// <summary>Directory for state (session, recents).</summary>
    string StateDirectory { get; }

    /// <summary>The system clipboard, for reading; an unsupported one reads nothing.</summary>
    ISystemClipboard Clipboard { get; }

    ConsoleCapabilities DetectConsole();

    /// <summary>
    /// Whether the terminal can be asked for its colours: not at <c>NO_COLOR</c>, not when not interactive, and not
    /// on an unsupported OS or terminal.
    /// </summary>
    /// <param name="capabilities">What <see cref="DetectConsole"/> found.</param>
    bool CanQueryColors(ConsoleCapabilities capabilities);

    /// <summary>
    /// Asks the terminal for its foreground, background and 16 palette colours (OSC 10, 11 and 4, short timeout),
    /// writing to the terminal and reading its answer. Null when unknown: callers keep
    /// <see cref="ConsoleCapabilities.IsLightBackground"/>. Call before the UI takes over the input.
    /// </summary>
    /// <param name="capabilities">What <see cref="DetectConsole"/> found.</param>
    TerminalColorAnswer? QueryColors(ConsoleCapabilities capabilities);
}
