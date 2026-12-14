namespace Gitunia.Tui.Tests.Fakes;

/// <summary>A state directory under the temp folder that is removed when the test ends.</summary>
public sealed class TempStateDirectory : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"gitunia-view-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(Path))
        {
            Directory.Delete(Path, recursive: true);
        }
    }
}
