namespace Gitunia.Core.Tests.Persistence;

/// <summary>
/// A unique directory under the system temp path, removed on dispose. On Windows a virus scanner or indexer can hold
/// a freshly written or renamed file open for a moment, so the removal retries briefly; a handle that outlives the
/// retries (a real leak) still fails the test.
/// </summary>
public sealed class TemporaryDirectory : IDisposable
{
    private const int DeleteAttempts = 10;
    private static readonly TimeSpan DeleteBackOff = TimeSpan.FromMilliseconds(50);

    public TemporaryDirectory()
    {
        DirectoryPath = Path.Combine(Path.GetTempPath(), $"gitunia-tests-{Guid.NewGuid().ToString("N")}");
        Directory.CreateDirectory(DirectoryPath);
    }

    public string DirectoryPath { get; }

    public void Dispose()
    {
        for (var attempt = 1; Directory.Exists(DirectoryPath); attempt++)
        {
            try
            {
                Directory.Delete(DirectoryPath, recursive: true);
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException && attempt < DeleteAttempts)
            {
                Thread.Sleep(DeleteBackOff * attempt);
            }
        }
    }
}
