using Gitunia.Platform.Clipboard;

namespace Gitunia.Tui.Tests.App.Startup;

/// <summary>A clipboard no test can read: the real one of the machine stays out of the tests.</summary>
public sealed class NoClipboard : ISystemClipboard
{
    public Task<string?> ReadAsync(CancellationToken cancellationToken) => Task.FromResult<string?>(null);
}
