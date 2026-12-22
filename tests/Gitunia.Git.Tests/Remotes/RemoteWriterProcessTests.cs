using System.Diagnostics;
using Gitunia.Git.Execution.Exceptions;
using Gitunia.Git.Remotes;
using Gitunia.Git.Remotes.Models;
using Gitunia.Git.Tests.Fixtures;
using Xunit;

namespace Gitunia.Git.Tests.Remotes;

/// <summary>What a fetch starts and stops: fake ssh, cancel mid-transfer, the prompt environment.</summary>
[Trait("Os", "Platform")]
public sealed class RemoteWriterProcessTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GivenASlowRemote_WhenCancellingTheFetch_ThenItStopsAndTheRepositoryIsConsistent()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The slow remote is a shell script.");
        using var repository = TestRepositories.WithOrigin();
        var before = repository.Git("rev-parse", "origin/main").Trim();
        RemoteWriterTests.CommitOnOriginWithoutFetching(repository);
        var slowSsh = Path.Combine(Path.GetDirectoryName(repository.OriginPath)!, "ssh");

        // Stands in for ssh and serves only the first bytes of the real upload-pack, then hangs mid-transfer.
        await WriteScriptAsync(
            slowSsh,
            $"#!/bin/sh\ngit upload-pack '{repository.OriginPath}' | (head -c 300; sleep 30)\n");
        repository.Git("remote", "add", "slow", "ssh://example.invalid/repo.git");
        var runner = repository.CreateIsolatedRunner();
        var writer = new RemoteWriter(new RemoteRunner(runner, name => name == "GIT_SSH_COMMAND" ? slowSsh : null));
        var location = await RemoteWriterTests.LocateAsync(repository);
        using var source = new CancellationTokenSource();

        var fetch = writer.FetchAsync(location, new FetchRequest("slow", false, false), null, source.Token);
        await Task.Delay(TimeSpan.FromMilliseconds(700), Token);
        await source.CancelAsync();
        var stopwatch = Stopwatch.StartNew();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetch);

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(10), "Cancel must not wait for the 30 s hang.");
        Assert.Equal(before, repository.Git("rev-parse", "origin/main").Trim());
        Assert.Equal(string.Empty, repository.Git("fsck", "--no-progress").Trim());
        var gitDirectory = Path.Combine(repository.WorkingTreePath, ".git");
        Assert.Empty(Directory.GetFiles(gitDirectory, "*.lock", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task GivenAnSshRemote_WhenFetching_ThenSshIsStartedInBatchMode()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The fake ssh is a shell script.");
        using var repository = TestRepositories.WithOrigin();
        var directory = Path.Combine(Path.GetTempPath(), $"gitunia-ssh-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var log = Path.Combine(directory, "args.log");
            var script = Path.Combine(directory, "ssh");
            await WriteScriptAsync(script, $"#!/bin/sh\necho \"$@\" > '{log}'\nexit 255\n");
            repository.Git("remote", "add", "remote-ssh", "ssh://example.invalid/repo.git");
            var runner = repository.CreateIsolatedRunner();
            var writer = new RemoteWriter(
                new RemoteRunner(runner, name => name == "GIT_SSH_COMMAND" ? script : null));
            var location = await RemoteWriterTests.LocateAsync(repository);

            await Assert.ThrowsAsync<GitCommandFailedException>(
                () => writer.FetchAsync(location, new FetchRequest("remote-ssh", false, false), null, Token));

            Assert.Contains("BatchMode=yes", await File.ReadAllTextAsync(log, Token), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task GivenARemoteCall_WhenFetching_ThenGitCredentialManagerMayNotPrompt()
    {
        using var repository = TestRepositories.WithOrigin();
        repository.Git("remote", "add", "remote-ssh", "ssh://example.invalid/repo.git");
        repository.Git("config", "core.sshCommand", "sh -c 'echo \"gcm=$GCM_INTERACTIVE\" >&2; exit 255'");
        var writer = new RemoteWriter(new RemoteRunner(repository.CreateIsolatedRunner(), _ => null));
        var location = await RemoteWriterTests.LocateAsync(repository);

        var failure = await Assert.ThrowsAsync<GitCommandFailedException>(
            () => writer.FetchAsync(location, new FetchRequest("remote-ssh", false, false), null, Token));

        Assert.Contains("gcm=never", failure.StandardError, StringComparison.Ordinal);
    }

    private static async Task WriteScriptAsync(string path, string content)
    {
        await File.WriteAllTextAsync(path, content, Token);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }
}
