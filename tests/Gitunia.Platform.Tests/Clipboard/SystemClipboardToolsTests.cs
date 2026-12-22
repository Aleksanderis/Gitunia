using System.Runtime.InteropServices;
using Gitunia.Platform.Clipboard;
using Xunit;

namespace Gitunia.Platform.Tests.Clipboard;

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
}
