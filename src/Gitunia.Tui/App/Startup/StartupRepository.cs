using Gitunia.Git.Repositories.Models;

namespace Gitunia.Tui.App.Startup;

/// <summary>What discovery found for the start.</summary>
/// <param name="Location">The repository to open on top of the restored session, null for none.</param>
/// <param name="Notice">A warning to show once the app runs, null for none.</param>
public sealed record StartupRepository(RepositoryLocation? Location, string? Notice = null);
