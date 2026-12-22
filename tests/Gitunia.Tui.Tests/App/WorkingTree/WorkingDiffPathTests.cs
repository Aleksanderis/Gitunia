using System.Diagnostics;
using Gitunia.Git.Tests.Fixtures;
using Xunit;

namespace Gitunia.Tui.Tests.App.WorkingTree;

/// <summary>File names only some systems allow: what the diff box shows for them.</summary>
[Trait("Os", "Platform")]
public sealed class WorkingDiffPathTests
{
    [Fact]
    public async Task GivenAFileWithAGlobInItsName_WhenSelected_ThenOnlyThatFilesDiffShows()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows file names cannot contain *.");

        using var repository = TestRepository.CreateCommitted(
            "base",
            new TestFile("a*.txt", "1\n"),
            new TestFile("ab.txt", "1\n"));
        repository.WriteFile("a*.txt", "star\n").WriteFile("ab.txt", "b\n");
        using var harness = await WorkingDiffControllerTests.Harness.OpenAsync(repository);

        Assert.Single(harness.Document().FileRows);
        Assert.Equal("M a*.txt", harness.Rows()[harness.Document().FileRows[0]]);
    }

    [Fact]
    public async Task GivenAPathThatIsNotValidUtf8_WhenSelected_ThenTheDiffBoxShowsItsChanges()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux allows file names that are not UTF-8.");
        using var repository = TestRepository.CreateCommitted("base", new TestFile("a.txt", "1\n"));
        CreateFileWithInvalidName(repository.WorkingTreePath);

        using var harness = await WorkingDiffControllerTests.Harness.OpenAsync(repository);

        Assert.Contains(harness.Rows(), row => row.Contains("added line", StringComparison.Ordinal));
    }

    private static void CreateFileWithInvalidName(string directory)
    {
        // The runtime cannot spell a non-UTF-8 name, so the shell creates the file from an octal escape.
        var startInfo = new ProcessStartInfo("sh") { WorkingDirectory = directory };
        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add("printf 'added line\\n' > \"$(printf 'bad\\377.txt')\"");
        using var process = Process.Start(startInfo)!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }
}
