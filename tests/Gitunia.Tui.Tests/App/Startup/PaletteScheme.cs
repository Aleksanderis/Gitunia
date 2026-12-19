using Xunit;

namespace Gitunia.Tui.Tests.App.Startup;

/// <summary>
/// Tests that leave the process-wide palette on another scheme than the default run alone, so tests that draw in
/// parallel never see it.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PaletteScheme
{
    public const string Name = "Palette";
}
