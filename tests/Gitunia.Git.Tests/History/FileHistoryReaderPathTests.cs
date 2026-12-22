using Gitunia.Git.Tests.Fixtures;
using Xunit;

namespace Gitunia.Git.Tests.History;

/// <summary>File names whose handling depends on the file system.</summary>
[Trait("Os", "Platform")]
public sealed class FileHistoryReaderPathTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GivenAPathWithSpacesAndNonAsciiLetters_WhenReadingItsHistory_ThenItIsFound()
    {
        using var repository = TestRepository.Create()
            .Commit("add", new TestFile("dir with space/日本 ü.txt", "x\n"))
            .Commit("edit", new TestFile("dir with space/日本 ü.txt", "y\n"));

        var entries = await FileHistoryReaderTests.ReadAsync(repository, "dir with space/日本 ü.txt");

        Assert.Equal(["edit", "add"], entries.Select(entry => entry.Subject));
        Assert.All(entries, entry => Assert.Equal("dir with space/日本 ü.txt", entry.Path));
    }

    [Fact]
    public async Task GivenAGlobCharacterInThePath_WhenReadingItsHistory_ThenOnlyThatFileIsMatched()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows file names cannot contain an asterisk.");

        using var repository = TestRepository.Create()
            .Commit("add star", new TestFile("a*.txt", "x\n"))
            .Commit("add other", new TestFile("ab.txt", "y\n"));

        var entries = await FileHistoryReaderTests.ReadAsync(repository, "a*.txt");

        Assert.Equal(["add star"], entries.Select(entry => entry.Subject));
    }
}
