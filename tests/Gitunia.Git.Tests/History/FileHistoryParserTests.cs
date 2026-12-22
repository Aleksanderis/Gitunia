using Gitunia.Git.Commits.Models;
using Gitunia.Git.History;
using Xunit;

namespace Gitunia.Git.Tests.History;

[Trait("Os", "Independent")]
public class FileHistoryParserTests
{
    private const string Unit = "\u001f";
    private const string Record = "\u001e";
    private const string Nul = "\0";

    [Fact]
    public void GivenAModifiedAndARenamedCommit_WhenParsing_ThenTheOlderCommitKeepsTheOldName()
    {
        var output =
            $"{Header('a', "Ann", "2026-11-02", "edit new")}{Nul}M{Nul}new name.txt{Nul}"
            + $"{Header('b', "Bob", "2026-11-01", "rename")}{Nul}\nR100{Nul}old ü.txt{Nul}new name.txt{Nul}"
            + $"{Header('c', "Cy", "2026-10-31", "add")}{Nul}A{Nul}old ü.txt{Nul}";

        var result = FileHistoryParser.Parse(output, "new name.txt");

        Assert.Empty(result.Warnings);
        Assert.Equal(["aaaaaaa", "bbbbbbb", "ccccccc"], result.Items.Select(entry => entry.Hash[..7]));
        Assert.Equal(["new name.txt", "new name.txt", "old ü.txt"], result.Items.Select(entry => entry.Path));
        Assert.Equal([null, "old ü.txt", null], result.Items.Select(entry => entry.OldPath));
        Assert.Equal(
            [FileChangeKind.Modified, FileChangeKind.Renamed, FileChangeKind.Added],
            result.Items.Select(entry => entry.Kind));
        Assert.Equal("rename", result.Items[1].Subject);
        Assert.Equal("Bob", result.Items[1].AuthorName);
        Assert.Equal("2026-11-01", result.Items[1].Date);
    }

    [Fact]
    public void GivenACommitWithoutAStatusLine_WhenParsing_ThenItTakesTheFollowedPath()
    {
        var output = $"{Header('a', "Ann", "2026-11-02", "merge")}{Nul}{Nul}";

        var result = FileHistoryParser.Parse(output, "kept.txt");

        var entry = Assert.Single(result.Items);
        Assert.Equal("kept.txt", entry.Path);
        Assert.Equal(FileChangeKind.Modified, entry.Kind);
    }

    [Fact]
    public void GivenARecordWithTooFewFields_WhenParsing_ThenItIsSkippedWithAWarning()
    {
        var output = $"{Record}aaa{Unit}Ann{Nul}M{Nul}x.txt{Nul}";

        var result = FileHistoryParser.Parse(output, "x.txt");

        Assert.Empty(result.Items);
        Assert.Single(result.Warnings);
    }

    [Fact]
    public void GivenEmptyOutput_WhenParsing_ThenThereAreNoEntries()
    {
        var result = FileHistoryParser.Parse(string.Empty, "x.txt");

        Assert.Empty(result.Items);
        Assert.Empty(result.Warnings);
    }

    private static string Header(char hash, string author, string date, string subject) =>
        string.Join(
            Unit,
            $"{Record}{date}",
            new string(hash, 40),
            string.Empty,
            author,
            "a@example.com",
            $"{date}T10:00:00+00:00",
            author,
            "a@example.com",
            $"{date}T10:00:00+00:00",
            $"{subject}\n\nbody\n");
}
