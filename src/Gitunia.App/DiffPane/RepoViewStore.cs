using System.Text.Json;
using Gitunia.Core.DiffPane;
using Gitunia.Core.Persistence;

namespace Gitunia.App.DiffPane;

/// <summary>
/// The diff view choices remembered per repository (#1527): <c>repo-view.json</c> in the state directory, next to
/// <c>session.json</c>, keyed by the repository's common git directory so all its worktrees share one entry. It is
/// machine-local state, never written to <c>config.json</c> or the repository. Only what the user changed is stored, so
/// the rest keeps following the defaults of the config file. A missing, unreadable or damaged file reads as "nothing
/// remembered"; a write that fails is ignored. The file is read once, on first use (it is small); writes run in the
/// background, one at a time.
/// </summary>
/// <param name="stateDirectory">The state directory (<c>IPlatform.StateDirectory</c>; tests pass a temp directory).</param>
/// <param name="defaults">The defaults of <c>config.json</c> to start with; the built-in ones when null.</param>
public sealed class RepoViewStore(string stateDirectory, DiffViewPrefs? defaults = null) : IDisposable
{
    /// <summary>The file's name inside the state directory.</summary>
    public const string FileName = "repo-view.json";

    private const long MaximumFileBytes = 1024 * 1024;

    private static readonly StringComparer KeyComparer =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private readonly string _path = Path.Combine(stateDirectory, FileName);
    private readonly ShutdownTasks _writes = new();
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly Lock _gate = new();
    private Dictionary<string, RepoViewOverrides>? _repositories;

    /// <summary>The defaults of <c>config.json</c>; a repository without an override starts from them.</summary>
    public DiffViewPrefs Defaults { get; set; } = defaults ?? DiffViewPrefs.Default;

    /// <summary>The overrides remembered for a repository, none when there are none.</summary>
    /// <param name="commonDirectory">The repository's common git directory.</param>
    public RepoViewOverrides OverridesOf(string commonDirectory)
    {
        lock (_gate)
        {
            var repositories = Repositories();

            return repositories.TryGetValue(commonDirectory, out var found) ? found : RepoViewOverrides.None;
        }
    }

    /// <summary>What a diff of the repository starts with: the defaults with its overrides laid over them.</summary>
    /// <param name="commonDirectory">The repository's common git directory.</param>
    public DiffViewPrefs Resolve(string commonDirectory) => OverridesOf(commonDirectory).Over(Defaults);

    /// <summary>Remembers the overrides of a repository (an empty one forgets it) and writes the file in the background.</summary>
    /// <param name="commonDirectory">The repository's common git directory.</param>
    /// <param name="overrides">The overrides now.</param>
    public void Remember(string commonDirectory, RepoViewOverrides overrides)
    {
        lock (_gate)
        {
            var repositories = Repositories();
            if (overrides.IsEmpty)
            {
                repositories.Remove(commonDirectory);
            }
            else
            {
                repositories[commonDirectory] = overrides;
            }
        }

        _writes.Run(WriteAsync);
    }

    /// <summary>Waits until the queued writes ended or the time passed.</summary>
    /// <param name="timeout">The longest wait.</param>
    public bool WaitForWrites(TimeSpan timeout) => _writes.Wait(timeout);

    /// <summary>Releases the write gate; wait for the writes first.</summary>
    public void Dispose() => _writeGate.Dispose();

    // Called with the gate held.
    private Dictionary<string, RepoViewOverrides> Repositories() => _repositories ??= Read();

    private Dictionary<string, RepoViewOverrides> Read()
    {
        var repositories = new Dictionary<string, RepoViewOverrides>(KeyComparer);
        try
        {
            var info = new FileInfo(_path);
            if (!info.Exists || info.Length > MaximumFileBytes)
            {
                return repositories;
            }

            using var stream = SharedFile.OpenRead(_path);
            var document = JsonSerializer.Deserialize(stream, RepoViewJsonContext.Default.RepoViewDocument);
            if (document is not { Version: RepoViewDocument.CurrentVersion, Repositories: { } stored })
            {
                return repositories;
            }

            foreach (var entry in stored)
            {
                if (entry.Value is { IsEmpty: false } remembered)
                {
                    repositories[entry.Key] = remembered;
                }
            }

            return repositories;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return repositories;
        }
    }

    private async Task WriteAsync()
    {
        await _writeGate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            byte[] bytes;
            lock (_gate)
            {
                var document = new RepoViewDocument(
                    RepoViewDocument.CurrentVersion,
                    new Dictionary<string, RepoViewOverrides>(Repositories(), KeyComparer));
                bytes = JsonSerializer.SerializeToUtf8Bytes(document, RepoViewJsonContext.Default.RepoViewDocument);
            }

            Directory.CreateDirectory(stateDirectory);
            await AtomicFileWriter.WriteAsync(_path, bytes, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The choices are a convenience: they are lost, and the next change writes again.
        }
        finally
        {
            _writeGate.Release();
        }
    }
}
