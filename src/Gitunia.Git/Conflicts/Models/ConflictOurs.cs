namespace Gitunia.Git.Conflicts.Models;

/// <summary>Our side of a conflicted path, against the commit: what dropping the conflict leaves behind.</summary>
public enum ConflictOurs
{
    /// <summary>The committed version.</summary>
    Committed,

    /// <summary>A version that was staged and not committed.</summary>
    Staged,

    /// <summary>No file, and the commit has none either.</summary>
    Absent,

    /// <summary>No file: its deletion was staged and not committed.</summary>
    StagedDeletion,
}
