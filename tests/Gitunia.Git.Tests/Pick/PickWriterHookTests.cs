using Gitunia.Git.Pick;
using Gitunia.Git.Repositories;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Tests.Fixtures;
using Xunit;

namespace Gitunia.Git.Tests.Pick;

/// <summary>Cancelling a pick while a hook runs: stopping the process tree differs by system.</summary>
[Trait("Os", "Platform")]
public sealed class PickWriterHookTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GivenACancelMidwayOfTwoCommits_WhenCherryPicking_ThenItIsRolledBackAndNotLeftInProgress()
    {
        using var repository = TestRepository.Create()
            .Commit("one", new TestFile("a.txt", "1"))
            .CheckoutNewBranch("topic")
            .Commit("topic two", new TestFile("b.txt", "2"))
            .Commit("topic three", new TestFile("c.txt", "3"))
            .Checkout("main");
        var tip = repository.Head;
        var hashes = new[] { PickWriterTests.Hash(repository, "topic~1"), PickWriterTests.Hash(repository, "topic") };
        var (writer, location) = await PickWriterTests.CreateAsync(repository);
        var marker = Path.Combine(repository.WorkingTreePath, ".git", "hook-ran");
        InstallSlowPostCommitHook(repository, marker);
        using var source = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var pick = writer.PickAsync(location, PickKind.CherryPick, hashes, null, source.Token);
        while (!File.Exists(marker))
        {
            await Task.Delay(20, Token);
        }

        await source.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pick);

        Assert.Equal(RepositoryOperation.None, new RepositoryOperationDetector().Detect(location));
        Assert.Equal(tip, repository.Head);
    }

    private static void InstallSlowPostCommitHook(TestRepository repository, string marker)
    {
        var hook = Path.Combine(repository.WorkingTreePath, ".git", "hooks", "post-commit");
        Directory.CreateDirectory(Path.GetDirectoryName(hook)!);
        File.WriteAllText(hook, $"#!/bin/sh\ntouch \"{marker.Replace('\\', '/')}\"\nsleep 30\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }
}
