namespace Gitunia.Git.Conflicts.Models;

/// <summary>A stash that still holds the stashed side of conflicted files.</summary>
/// <param name="Name">The name to show, such as <c>stash@{0}</c>.</param>
/// <param name="CommitHash">The stash commit, which stays right when the stack changes.</param>
public sealed record StashHolder(string Name, string CommitHash);
