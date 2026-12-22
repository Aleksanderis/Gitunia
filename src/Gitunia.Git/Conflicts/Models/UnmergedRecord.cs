namespace Gitunia.Git.Conflicts.Models;

/// <summary>One stage of an unmerged path as <c>git ls-files --unmerged</c> lists it.</summary>
/// <param name="Path">The conflicted path.</param>
/// <param name="Mode">The file mode of the stage.</param>
/// <param name="BlobId">The blob of the stage.</param>
/// <param name="Stage">1 for the base, 2 for ours, 3 for theirs.</param>
public sealed record UnmergedRecord(string Path, string Mode, string BlobId, string Stage);
