using System.Runtime.Versioning;
using Gitunia.Git.Operations.Models;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Tests.Fixtures;
using Xunit;

namespace Gitunia.Git.Tests.Operations;

/// <summary>No editor from the environment is started on any system.</summary>
[Trait("Os", "Platform")]
public sealed class OperationWriterEditorTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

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
