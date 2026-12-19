using Gitunia.App;
using Gitunia.Core.Config;
using Gitunia.Git.Execution.Exceptions;
using Gitunia.Git.Execution.Models;

namespace Gitunia.Tui.App.Startup;

/// <summary>Decides which folder a start opens (the argument, or the current directory) and resolves it.</summary>
/// <param name="services">Discovery and the graph prefetch.</param>
/// <param name="configDirectory">The directory holding <c>config.json</c>.</param>
/// <param name="currentDirectory">Where the app was started; null asks the process.</param>
public sealed class StartupRepositoryResolver(
    GitServices services,
    string configDirectory,
    Func<string>? currentDirectory = null)
{
    private readonly Func<string> _currentDirectory = currentDirectory ?? Directory.GetCurrentDirectory;

    /// <summary>
    /// The path argument; without one the current directory with <c>--single</c> or when <c>openCurrentDirectory</c>
    /// is on. Read once, at
    /// startup: from here on the path is passed explicitly.
    /// </summary>
    /// <param name="argument">The path of the command line, null for none.</param>
    /// <param name="isSingle">The command line has <c>--single</c>.</param>
    public StartupTarget Target(string? argument, bool isSingle = false)
    {
        if (argument is not null || (!isSingle && !OpensCurrentDirectory()))
        {
            return new StartupTarget(argument, IsCurrentDirectory: false);
        }

        try
        {
            return new StartupTarget(_currentDirectory(), IsCurrentDirectory: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The folder was deleted or cannot be read: start as without the setting.
            return new StartupTarget(null, IsCurrentDirectory: false);
        }
    }

    /// <summary>
    /// Discovery, then the git version check (the first failure wins). A failure drops the unclaimed prefetch. The
    /// current directory outside a repository opens nothing; another failure to open it becomes the notice.
    /// </summary>
    /// <param name="target">What <see cref="Target"/> chose.</param>
    /// <param name="versionCheck">The running git version check; its failure is always thrown.</param>
    /// <exception cref="GitException">The given path cannot be opened, or git is missing or too old.</exception>
    public async Task<StartupRepository> ResolveAsync(StartupTarget target, Task<GitVersion> versionCheck)
    {
        try
        {
            var repository = await DiscoverAsync(target).ConfigureAwait(false);
            await versionCheck.ConfigureAwait(false);

            return repository;
        }
        catch (GitException)
        {
            services.RepositoryLoader.DiscardPrefetch();
            throw;
        }
    }

    private async Task<StartupRepository> DiscoverAsync(StartupTarget target)
    {
        if (target.Path is null)
        {
            return new StartupRepository(null);
        }

        try
        {
            var location = await services.Discovery.DiscoverAsync(target.Path, CancellationToken.None)
                .ConfigureAwait(false);
            services.RepositoryLoader.ConfirmPrefetch(location);

            return new StartupRepository(location);
        }
        catch (NotARepositoryException) when (target.IsCurrentDirectory)
        {
            services.RepositoryLoader.DiscardPrefetch();

            return new StartupRepository(null);
        }
        catch (GitException exception) when (target.IsCurrentDirectory)
        {
            services.RepositoryLoader.DiscardPrefetch();

            return new StartupRepository(null, $"The current directory was not opened: {exception.Message}");
        }
    }

    // A one-off blocking read of the small config file, before any UI exists. Its problems are reported by the shell,
    // which reads the file again.
    private bool OpensCurrentDirectory()
    {
        var loaded = new ConfigLoader(configDirectory).LoadAsync(CancellationToken.None).GetAwaiter().GetResult();

        return OptionsConfigurator.ParseOpenCurrentDirectory(loaded.Document.OpenCurrentDirectory, []);
    }
}
