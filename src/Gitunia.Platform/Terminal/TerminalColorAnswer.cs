namespace Gitunia.Platform.Terminal;

/// <summary>What the terminal answered to the colour queries.</summary>
/// <param name="IsLight">The background is light; null when the terminal did not say what its background is.</param>
/// <param name="Colors">All colours; null unless every one of them was answered.</param>
public sealed record TerminalColorAnswer(bool? IsLight, TerminalColors? Colors);
