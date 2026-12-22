using System.Runtime.InteropServices;
using Gitunia.Platform.Clipboard;
using Xunit;

namespace Gitunia.Platform.Tests.Clipboard;

[Trait("Os", "Platform")]
public class SystemClipboardToolsTests
{
    [Fact]
    public void GivenWindows_WhenListingTools_ThenPowerShellReadsTheRawClipboardAsUtf8()
    {
        var tools = SystemClipboard.ToolsFor(OSPlatform.Windows);

        Assert.Equal(["powershell.exe", "pwsh.exe"], tools.Select(tool => tool.Program));
        Assert.All(tools, tool => Assert.Contains("Get-Clipboard -Raw", tool.Arguments[^1], StringComparison.Ordinal));
        Assert.All(tools, tool => Assert.Contains("UTF8", tool.Arguments[^1], StringComparison.Ordinal));
        Assert.All(tools, tool => Assert.Null(tool.DisplayVariable));
    }

    [Fact]
    public void GivenMacOs_WhenListingTools_ThenPbPasteReads()
    {
        var tool = Assert.Single(SystemClipboard.ToolsFor(OSPlatform.OSX));

        Assert.Equal("pbpaste", tool.Program);
        Assert.Null(tool.DisplayVariable);
    }

    [Fact]
    public void GivenLinux_WhenListingTools_ThenEachNeedsItsDisplay()
    {
        var tools = SystemClipboard.ToolsFor(OSPlatform.Linux);

        Assert.Equal(["wl-paste", "xclip", "xsel"], tools.Select(tool => tool.Program));
        Assert.All(tools, tool => Assert.NotNull(tool.DisplayVariable));
    }

    [Fact]
    public void GivenAnotherSystem_WhenListingTools_ThenThereAreNone() =>
        Assert.Empty(SystemClipboard.ToolsFor(OSPlatform.FreeBSD));

    [Fact]
    public void GivenRelativePathEntries_WhenLocatingATool_ThenOnlyAFullyQualifiedEntryCounts()
    {
        // Under the current directory on purpose: GetRelativePath across drives (CI win-arm64: cwd on D:, temp on C:)
        // returns the absolute path, which is not a relative entry at all.
        var directory = Directory.CreateDirectory(
            Path.Combine(Environment.CurrentDirectory, $"gitunia-clipboard-{Guid.NewGuid():N}")).FullName;
        try
        {
            var program = Path.Combine(directory, "wl-paste");
            File.WriteAllText(program, string.Empty);
            var relative = Path.GetRelativePath(Environment.CurrentDirectory, directory);
            Assert.False(Path.IsPathFullyQualified(relative), relative);

            var fromRelative = SystemClipboard.Locate("wl-paste", $"{relative}{Path.PathSeparator}.");
            var fromAbsolute = SystemClipboard.Locate("wl-paste", $".{Path.PathSeparator}{directory}");

            Assert.Null(fromRelative);
            Assert.Equal(program, fromAbsolute);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void GivenNoPath_WhenLocatingATool_ThenThereIsNone() => Assert.Null(SystemClipboard.Locate("xclip", null));
}
