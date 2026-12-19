using Gitunia.Git;
using Gitunia.Git.Commits.Models;
using Gitunia.Git.History.Models;
using Xunit;

namespace Gitunia.Tui.Tests.Fakes;

/// <summary>History entries with the commit details the history screens show.</summary>
internal static class HistoryCommits
{
    public const string Author = "Ann Example";

    private static readonly DateTimeOffset Time = new(2026, 11, 2, 9, 30, 0, TimeSpan.FromHours(2));

    public static FileHistoryEntry Entry(string message)
    {
        Assert.True(ObjectId.TryParse(System.Text.Encoding.ASCII.GetBytes(new string('a', 40)), out var id));
        var details = new CommitDetails(id, [], Author, "ann@example.com", Time, Author, "ann@example.com", Time, message, []);

        return new FileHistoryEntry(
            id.ToString(),
            Author,
            "2026-11-02 09:30",
            details.Subject,
            "a.txt",
            null,
            FileChangeKind.Modified,
            Details: details);
    }
}
