namespace Gitunia.Core.Tests.Persistence;

/// <summary>
/// A unique directory under the system temp path, removed on dispose. On Windows a virus scanner or indexer can hold a freshly
/// written or renamed file open for a moment, so the removal retries briefly; a directory that still cannot go is left behind
/// (the temp path is cleaned by the OS) instead of failing a test that already passed.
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
        for (var attempt = 1; attempt <= DeleteAttempts && Directory.Exists(DirectoryPath); attempt++)
        {
            try
            {
                Directory.Delete(DirectoryPath, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(DeleteBackOff * attempt);
            }
        }
    }
}
