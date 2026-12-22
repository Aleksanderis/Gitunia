using System.Runtime.Versioning;
using Gitunia.Git.Operations.Models;
using Gitunia.Git.Repositories;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Tests.Fixtures;
using Xunit;

namespace Gitunia.Git.Tests.Operations;

/// <summary>Continuing as git does it on this system: the merge commit, and no editor from the environment (shell script, not Windows).</summary>
[Trait("Os", "Platform")]
public sealed class OperationWriterEditorTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GivenResolvedMerge_WhenContinuing_ThenMergeCommitIsMadeWithItsPreparedMessage()
    {
        using var repository = TestRepositories.Conflicted();
        var (writer, location) = await OperationWriterTests.CreateAsync(repository);
        OperationWriterTests.Resolve(repository);

        var result = await writer.ContinueAsync(location, RepositoryOperation.Merge, Token);

        Assert.Equal(OperationOutcome.Completed, result.Outcome);
        Assert.Equal(repository.Head, result.Head);
        Assert.Equal(2, repository.Git("rev-list", "--parents", "-n", "1", "HEAD").Trim().Split(' ').Length - 1);
        Assert.Equal("Merge other", repository.Git("log", "-1", "--format=%s").Trim());
        Assert.Equal(RepositoryOperation.None, new RepositoryOperationDetector().Detect(location));
    }

    [Theory]
    [InlineData(RepositoryOperation.Merge)]
    [InlineData(RepositoryOperation.Rebase)]
    [InlineData(RepositoryOperation.CherryPick)]
    [InlineData(RepositoryOperation.Revert)]
    [UnsupportedOSPlatform("windows")]
    public async Task GivenAnEditorInTheEnvironment_WhenContinuing_ThenItIsNeverStarted(RepositoryOperation operation)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The recording editor is a shell script");
        using var repository = operation switch
        {
            RepositoryOperation.Merge => TestRepositories.Conflicted(),
            RepositoryOperation.Rebase => TestRepositories.RebaseConflicted(),
            RepositoryOperation.CherryPick => TestRepositories.CherryPickConflicted(),
            _ => TestRepositories.RevertConflicted(),
        };
        var marker = Path.Combine(repository.WorkingTreePath, "..", $"editor-ran-{Guid.NewGuid():N}");
        var script = Path.Combine(repository.WorkingTreePath, "..", $"editor-{Guid.NewGuid():N}.sh");
        await File.WriteAllTextAsync(script, $"#!/bin/sh\ntouch \"{marker}\"\n", Token);
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var configured = new Dictionary<string, string?> { ["VISUAL"] = script, ["EDITOR"] = script };
        var (writer, location) = await OperationWriterTests.CreateAsync(repository, configured);
        OperationWriterTests.Resolve(repository);

        var result = await writer.ContinueAsync(location, operation, Token);

        Assert.Equal(OperationOutcome.Completed, result.Outcome);
        Assert.False(File.Exists(marker));
    }
}
