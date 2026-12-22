using Gitunia.Core.Config;
using Gitunia.Git.Execution.Exceptions;
using Gitunia.Git.Execution.Models;
using Gitunia.Git.Tests.Fixtures;
using Gitunia.Tui.App.Startup;
using Xunit;

namespace Gitunia.Tui.Tests.App.Startup;

[Trait("Os", "Platform")]
public sealed class StartupRepositoryResolverTests : IDisposable
{
    private const string OpensCurrentDirectory = """{ "openCurrentDirectory": true }""";

    private readonly string _root = Directory.CreateTempSubdirectory("gitunia-startup-").FullName;
    private readonly TestRepository _repository = TestRepository.CreateCommitted("root", new TestFile("a.txt", "one\n"));
    private static readonly Task<GitVersion> Version = Task.FromResult(new GitVersion(2, 40, 0));

    [Fact]
    public async Task GivenTheSettingOn_WhenStartingWithoutAPath_ThenTheCurrentDirectoryRepositoryOpens()
    {
        var subdirectory = Directory.CreateDirectory(Path.Combine(_repository.WorkingTreePath, "sub")).FullName;
        var resolver = Resolver(OpensCurrentDirectory, subdirectory);

        var repository = await resolver.ResolveAsync(resolver.Target(null), Version);

        Assert.Equal(
            Path.GetFileName(_repository.WorkingTreePath),
            Path.GetFileName(repository.Location?.WorkingTreePath));
        Assert.Null(repository.Notice);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "openCurrentDirectory": false }""")]
    public void GivenSingle_WhenStartingWithoutAPath_ThenTheCurrentDirectoryIsTargeted(string config)
    {
        var resolver = Resolver(config, _repository.WorkingTreePath);

        var target = resolver.Target(null, isSingle: true);

        Assert.Equal(new StartupTarget(_repository.WorkingTreePath, IsCurrentDirectory: true), target);
    }

    [Fact]
    public void GivenSingle_WhenStartingWithAPath_ThenThePathIsTargeted()
    {
        var resolver = Resolver("{}", _repository.WorkingTreePath);

        var target = resolver.Target("elsewhere", isSingle: true);

        Assert.Equal(new StartupTarget("elsewhere", IsCurrentDirectory: false), target);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "openCurrentDirectory": false }""")]
    public void GivenTheSettingOff_WhenStartingWithoutAPath_ThenNothingIsTargeted(string config)
    {
        var resolver = Resolver(config, _repository.WorkingTreePath);

        var target = resolver.Target(null);

        Assert.Null(target.Path);
    }

    [Fact]
    public void GivenTheSettingOn_WhenStartingWithAPath_ThenThePathWins()
    {
        var resolver = Resolver(OpensCurrentDirectory, _repository.WorkingTreePath);

        var target = resolver.Target("elsewhere");

        Assert.Equal(new StartupTarget("elsewhere", IsCurrentDirectory: false), target);
    }

    [Fact]
    public async Task GivenACurrentDirectoryOutsideARepository_WhenResolving_ThenNothingOpensAndNothingFails()
    {
        var resolver = Resolver(OpensCurrentDirectory, _root);

        var repository = await resolver.ResolveAsync(resolver.Target(null), Version);

        Assert.Equal(new StartupRepository(null), repository);
    }

    [Fact]
    public async Task GivenAPathOutsideARepository_WhenResolving_ThenItFails()
    {
        var resolver = Resolver("{}", _root);

        await Assert.ThrowsAsync<NotARepositoryException>(
            () => resolver.ResolveAsync(resolver.Target(_root), Version));
    }

    [Fact]
    public async Task GivenACurrentDirectoryGitRefuses_WhenResolving_ThenTheStartGoesOnWithANotice()
    {
        File.AppendAllText(Path.Combine(_repository.WorkingTreePath, ".git", "config"), "[broken\n");
        var resolver = Resolver(OpensCurrentDirectory, _repository.WorkingTreePath);

        var repository = await resolver.ResolveAsync(resolver.Target(null), Version);

        Assert.Null(repository.Location);
        Assert.StartsWith("The current directory was not opened", repository.Notice);
    }

    public void Dispose()
    {
        _repository.Dispose();
        Directory.Delete(_root, true);
    }

    private StartupRepositoryResolver Resolver(string config, string currentDirectory)
    {
        var configDirectory = Path.Combine(_root, "config");
        Directory.CreateDirectory(configDirectory);
        File.WriteAllText(Path.Combine(configDirectory, ConfigLoader.FileName), config);

        return new StartupRepositoryResolver(TestGit.Services, configDirectory, () => currentDirectory);
    }
}
