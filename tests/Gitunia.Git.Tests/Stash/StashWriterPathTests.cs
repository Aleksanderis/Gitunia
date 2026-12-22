using Gitunia.Git.Stash.Models;
using Gitunia.Git.Tests.Fixtures;
using Xunit;

namespace Gitunia.Git.Tests.Stash;

/// <summary>Restoring from a stash where paths and line endings matter.</summary>
[Trait("Os", "Platform")]
public sealed class StashWriterPathTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GivenPathWithGlobCharacters_WhenRestoring_ThenOnlyThatLiteralFileChanges()
    {
        using var repository = TestRepository.Create()
            .Commit("Initial", new TestFile("a[b].txt", "one\n"), new TestFile("ab.txt", "two\n"));
        repository.WriteFile("a[b].txt", "stashed one\n");
        repository.WriteFile("ab.txt", "stashed two\n");
        repository.Git("stash", "push", "-q");
        repository.WriteFile("a[b].txt", "local one\n");
        repository.WriteFile("ab.txt", "local two\n");
        var location = await StashWriterTests.LocateAsync(repository);
        var entry = await StashWriterTests.TopAsync(location);

        await StashWriterTests.Writer.RestoreFileAsync(location, entry, StashWriterTests.TrackedFile("a[b].txt"), Token);

        Assert.Equal("stashed one\n", File.ReadAllText(Path.Combine(repository.WorkingTreePath, "a[b].txt")));
        Assert.Equal("local two\n", File.ReadAllText(Path.Combine(repository.WorkingTreePath, "ab.txt")));
    }

    [Fact]
    public async Task GivenAutoCrlfAndCrlfFile_WhenRestoring_ThenTheBackupHasTheExactBytesOnDisk()
    {
        using var repository = TestRepositories.WithStash();
        repository.Git("config", "core.autocrlf", "true");
        var path = Path.Combine(repository.WorkingTreePath, "file.txt");
        File.WriteAllBytes(path, "local\r\nlines\r\n"u8.ToArray());
        var location = await StashWriterTests.LocateAsync(repository);
        var entry = await StashWriterTests.TopAsync(location);

        var result = await StashWriterTests.Writer.RestoreFileAsync(location, entry, StashWriterTests.TrackedFile("file.txt"), Token);

        Assert.Equal(StashRestoreState.Overwrites, result.State);
        Assert.Equal("local\r\nlines\r\n", repository.Git("cat-file", "blob", result.BackupBlob!));
    }
}
