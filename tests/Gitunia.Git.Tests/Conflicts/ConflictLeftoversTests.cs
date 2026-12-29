using Gitunia.Git.Conflicts;
using Gitunia.Git.Conflicts.Models;
using Gitunia.Git.Execution;
using Gitunia.Git.Repositories;
using Gitunia.Git.Repositories.Models;
using Gitunia.Git.Status;
using Gitunia.Git.Status.Models;
using Gitunia.Git.Tests.Fixtures;
using Xunit;

namespace Gitunia.Git.Tests.Conflicts;

// The conflicts that stay when no operation is in progress: which stash still holds them, and dropping one file.
[Trait("Os", "Platform")]
public class ConflictLeftoversTests
{
    private const string Greeting = "greeting.txt";
    private const string Menu = "menu.txt";

    // A space and glob characters: the path must be taken literally.
    private const string OddName = "a [1] é.txt";

    private static readonly GitRunner Runner = IsolatedGit.CreateRunner();
    private static readonly RepositoryDiscovery Discovery = new(Runner);
    private static readonly StatusReader Status = new(Runner);
    private static readonly ConflictLeftovers Leftovers = new(Runner);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task GivenAnAutostashRebaseThatConflicts_WhenLookingForTheStash_ThenTheAutostashHoldsBothFiles()
    {
        using var repository = Base();
        repository.CheckoutNewBranch("feature").Commit("feature", new TestFile("feature.txt", "work\n"));
        repository.Checkout("main")
            .Commit("main", new TestFile(Greeting, "upstream\n"), new TestFile(Menu, "stew\n"));
        repository.Checkout("feature").WriteFile(Greeting, "mine\n").WriteFile(Menu, "broth\n");
        repository.Git("-c", "rebase.autoStash=true", "rebase", "main");

        var (location, conflicts) = await ConflictsAsync(repository);
        var stash = await Leftovers.FindStashAsync(location, conflicts, Token);

        Assert.Equal(2, conflicts.Count);
        Assert.Equal(new StashHolder("stash@{0}", Hash(repository, "stash@{0}")), stash);
    }

    [Fact]
    public async Task GivenAStashPopThatConflicts_WhenLookingForTheStash_ThenTheKeptStashHoldsIt()
    {
        using var repository = PoppedIntoConflict();

        var (location, conflicts) = await ConflictsAsync(repository);
        var stash = await Leftovers.FindStashAsync(location, conflicts, Token);

        Assert.Equal(new StashHolder("stash@{0}", Hash(repository, "stash@{0}")), stash);
    }

    [Fact]
    public async Task GivenOnlyAStashWithoutTheFile_WhenLookingForTheStash_ThenThereIsNone()
    {
        using var repository = Base();
        repository.WriteFile(Menu, "unrelated\n").Git("stash", "push", "-q");
        repository.WriteFile(Greeting, "mine\n").Git("stash", "push", "-q");
        repository.Commit("theirs", new TestFile(Greeting, "committed\n"));
        repository.Git(["stash", "pop", "-q"], acceptedExitCodes: [1]);
        repository.Git("stash", "drop", "-q", "stash@{0}");

        var (location, conflicts) = await ConflictsAsync(repository);
        var stash = await Leftovers.FindStashAsync(location, conflicts, Token);

        Assert.Single(conflicts);
        Assert.Null(stash);
    }

    [Fact]
    public async Task GivenAStashWithOtherContentOfTheFile_WhenLookingForTheStash_ThenThereIsNone()
    {
        using var repository = Base();
        repository.WriteFile(Greeting, "older words\n").Git("stash", "push", "-q");
        repository.WriteFile(Greeting, "mine\n").Git("stash", "push", "-q");
        repository.Commit("theirs", new TestFile(Greeting, "committed\n"));
        repository.Git(["stash", "pop", "-q"], acceptedExitCodes: [1]);
        repository.Git("stash", "drop", "-q", "stash@{0}");

        var (location, conflicts) = await ConflictsAsync(repository);

        Assert.Null(await Leftovers.FindStashAsync(location, conflicts, Token));
    }

    [Fact]
    public async Task GivenANewerStashWithoutTheFile_WhenLookingForTheStash_ThenTheOlderHolderIsNamed()
    {
        using var repository = PoppedIntoConflict();
        var holder = Hash(repository, "stash@{0}");

        StoreAnEmptyStash(repository);

        var (location, conflicts) = await ConflictsAsync(repository);

        Assert.Equal(new StashHolder("stash@{1}", holder), await Leftovers.FindStashAsync(location, conflicts, Token));
    }

    [Fact]
    public async Task GivenAStashThatDeletedTheFile_WhenLookingForTheStash_ThenItIsNamed()
    {
        using var repository = Base();
        repository.Git("rm", "-q", Greeting);
        repository.Git("stash", "push", "-q");
        repository.Commit("changed", new TestFile(Greeting, "committed\n"));
        repository.Git(["stash", "pop", "-q"], acceptedExitCodes: [1]);

        var (location, conflicts) = await ConflictsAsync(repository);

        Assert.Equal(ConflictKind.DeletedByThem, Assert.Single(conflicts).Conflict);
        Assert.NotNull(await Leftovers.FindStashAsync(location, conflicts, Token));
    }

    [Fact]
    public async Task GivenAStashThatNeverTouchedTheFile_WhenASquashConflicts_ThenItIsNotTheHolder()
    {
        using var repository = Base();
        repository.CheckoutNewBranch("other").Commit("theirs", new TestFile(Greeting, "theirs\n"));
        repository.Checkout("main").Commit("ours", new TestFile(Greeting, "ours\n"));
        repository.Checkout("other").WriteFile(Menu, "unrelated\n").Git("stash", "push", "-q");
        repository.Checkout("main").Git(["merge", "--squash", "other"], acceptedExitCodes: [1]);

        var (location, conflicts) = await ConflictsAsync(repository);

        Assert.Single(conflicts);
        Assert.Null(await Leftovers.FindStashAsync(location, conflicts, Token));
    }

    [Theory]
    [InlineData("staged words\n", ConflictOurs.Staged)]
    [InlineData("committed\n", ConflictOurs.Committed)]
    public async Task GivenWhatWasStagedBeforeTheStashArrived_WhenRestoring_ThenItIsStillThere(
        string staged,
        ConflictOurs expected)
    {
        using var repository = Base();
        repository.WriteFile(Greeting, "mine\n").Git("stash", "push", "-q");
        repository.Commit("theirs", new TestFile(Greeting, "committed\n"));
        repository.WriteFile(Greeting, staged).Git("add", Greeting);
        repository.Git(["stash", "apply", "-q"], acceptedExitCodes: [1]);
        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);

        var ours = await Leftovers.ReadOursAsync(location, Greeting, Token);
        var restored = await Leftovers.RestoreOursAsync(location, Greeting, Token);

        Assert.Equal((expected, true), (ours, restored));
        Assert.Equal(staged, Read(repository, Greeting));
        Assert.Equal(staged, repository.Git("show", ":" + Greeting));
    }

    [Fact]
    public async Task GivenAFileOnlyStagedAsNew_WhenRestoring_ThenTheStagedFileStays()
    {
        using var repository = Base();
        repository.WriteFile(OddName, "stashed\n").Git("add", "-A");
        repository.Git("stash", "push", "-q");
        repository.WriteFile(OddName, "staged\n").Git("add", "-A");
        repository.Git(["stash", "apply", "-q"], acceptedExitCodes: [1]);
        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);

        var ours = await Leftovers.ReadOursAsync(location, OddName, Token);
        await Leftovers.RestoreOursAsync(location, OddName, Token);

        Assert.Equal(ConflictOurs.Staged, ours);
        Assert.Equal("staged\n", Read(repository, OddName));
    }

    [Fact]
    public async Task GivenANameThatIsNotUtf8_WhenRestoring_ThenItIsRefused()
    {
        using var repository = Base();
        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);

        await Assert.ThrowsAsync<ArgumentException>(
            () => Leftovers.RestoreOursAsync(location, "caf\uDCE9.txt", Token));
    }

    [Fact]
    public async Task GivenASquashThatConflicts_WhenAskingWhoHoldsIt_ThenOnlyItsOwnIncomingSideCounts()
    {
        using var repository = Base();
        repository.CheckoutNewBranch("other").Commit("theirs", new TestFile(Greeting, "theirs\n"));
        repository.Checkout("main").Commit("ours", new TestFile(Greeting, "ours\n"));
        repository.Git(["merge", "--squash", "other"], acceptedExitCodes: [1]);
        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);

        var squashed = await Leftovers.IsHeldBySquashAsync(location, [Greeting], Token);
        repository.Git("restore", "--source=HEAD", "--staged", "--worktree", Greeting);
        repository.WriteFile(Greeting, "mine\n").Git("stash", "push", "-q");
        repository.Commit("moved", new TestFile(Greeting, "moved\n"));
        repository.Git(["stash", "apply", "-q"], acceptedExitCodes: [1]);
        var later = await Leftovers.IsHeldBySquashAsync(location, [Greeting], Token);

        Assert.Equal((true, false), (squashed, later));
    }

    [Fact]
    public async Task GivenNoConflicts_WhenLookingForTheStash_ThenThereIsNone()
    {
        using var repository = Base();
        repository.WriteFile(Greeting, "mine\n").Git("stash", "push", "-q");

        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);

        Assert.Null(await Leftovers.FindStashAsync(location, [], Token));
    }

    [Fact]
    public async Task GivenTwoConflictedFiles_WhenRestoringOne_ThenOnlyItIsAsCommittedAndTheStashStays()
    {
        using var repository = Base();
        repository.Commit("odd", new TestFile(OddName, "base\n"));
        repository.WriteFile(OddName, "mine\n").WriteFile(Menu, "broth\n").Git("stash", "push", "-q");
        repository.Commit("theirs", new TestFile(OddName, "committed\n"), new TestFile(Menu, "stew\n"));
        repository.Git(["stash", "pop", "-q"], acceptedExitCodes: [1]);
        var menuBefore = Read(repository, Menu);
        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);

        var restored = await Leftovers.RestoreOursAsync(location, OddName, Token);

        Assert.True(restored);
        Assert.Equal("committed\n", Read(repository, OddName));
        Assert.Equal(menuBefore, Read(repository, Menu));
        Assert.Equal("UU menu.txt\n", repository.Git("status", "--porcelain"));
        Assert.Single(repository.Git("stash", "list").Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public async Task GivenAFileTheCommitDeleted_WhenRestoring_ThenItIsRemoved()
    {
        using var repository = Base();
        repository.WriteFile(Greeting, "mine\n").Git("stash", "push", "-q");
        repository.Git("rm", "-q", Greeting);
        repository.Git("commit", "-q", "-m", "delete");
        repository.Git(["stash", "pop", "-q"], acceptedExitCodes: [1]);
        var (location, conflicts) = await ConflictsAsync(repository);

        var restored = await Leftovers.RestoreOursAsync(location, Greeting, Token);

        Assert.Equal(ConflictKind.DeletedByUs, Assert.Single(conflicts).Conflict);
        Assert.True(restored);
        Assert.False(File.Exists(Path.Combine(repository.WorkingTreePath, Greeting)));
        Assert.Equal(ConflictOurs.Absent, await Leftovers.ReadOursAsync(location, Greeting, Token));
        Assert.Equal(string.Empty, repository.Git("status", "--porcelain"));
    }

    [Fact]
    public async Task GivenAFileThatIsNotConflicted_WhenRestoring_ThenNothingChanges()
    {
        using var repository = Base();
        repository.WriteFile(Greeting, "edited\n");
        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);

        var restored = await Leftovers.RestoreOursAsync(location, Greeting, Token);

        Assert.False(restored);
        Assert.Equal("edited\n", Read(repository, Greeting));
    }

    [Theory]
    [InlineData(true, false, "theirs\n", "A  a [1] é.txt")]
    [InlineData(true, true, "mine\n", "")]
    [InlineData(false, false, null, "")]
    [InlineData(false, true, null, "D  a [1] é.txt")]
    public async Task GivenAFileOneSideDeleted_WhenSettling_ThenItIsKeptOrDeletedAndStaged(
        bool keeps,
        bool isDeletedByThem,
        string? content,
        string status)
    {
        using var repository = DeletedOnOneSide(isDeletedByThem);
        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);

        var settled = await Leftovers.SettleAsync(location, OddName, keeps, Token);

        Assert.True(settled);
        var isThere = File.Exists(Path.Combine(repository.WorkingTreePath, OddName));
        Assert.Equal(content, isThere ? Read(repository, OddName) : null);
        Assert.Equal(status, ShortStatus(repository));
    }

    [Theory]
    [InlineData(true, "mine\n")]
    [InlineData(false, "theirs\n")]
    public async Task GivenTheFileIsMissingOnDisk_WhenKeeping_ThenTheVersionThereIsComesBack(
        bool isDeletedByThem,
        string content)
    {
        using var repository = DeletedOnOneSide(isDeletedByThem);
        File.Delete(Path.Combine(repository.WorkingTreePath, OddName));
        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);

        Assert.True(await Leftovers.SettleAsync(location, OddName, true, Token));

        Assert.Equal(content, Read(repository, OddName));
        Assert.Empty(repository.Git("ls-files", "--unmerged"));
    }

    [Fact]
    public async Task GivenEditsInTheFile_WhenKeeping_ThenTheyAreStaged()
    {
        using var repository = DeletedOnOneSide(false);
        repository.WriteFile(OddName, "edited\n");
        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);

        await Leftovers.SettleAsync(location, OddName, true, Token);

        Assert.Equal("edited\n", repository.Git("show", $":{OddName}"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GivenAFileBothSidesChanged_WhenSettling_ThenNothingChanges(bool keeps)
    {
        using var repository = PoppedIntoConflict();
        var before = Read(repository, Greeting);
        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);

        Assert.False(await Leftovers.SettleAsync(location, Greeting, keeps, Token));

        Assert.Equal(before, Read(repository, Greeting));
        Assert.NotEmpty(repository.Git("ls-files", "--unmerged"));
    }

    [Fact]
    public async Task GivenAFileRenamedDifferentlyOnBothSides_WhenSettlingEachPath_ThenNoConflictIsLeft()
    {
        using var repository = Base();
        repository.CheckoutNewBranch("other").Git("mv", Menu, "theirs.txt");
        repository.Git("commit", "-q", "-m", "theirs");
        repository.Checkout("main").Git("mv", Menu, "ours.txt");
        repository.Git("commit", "-q", "-m", "ours");
        repository.MergeExpectingConflict("other");
        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);

        Assert.False(await Leftovers.SettleAsync(location, Menu, true, Token));
        Assert.True(await Leftovers.SettleAsync(location, Menu, false, Token));
        Assert.True(await Leftovers.SettleAsync(location, "ours.txt", true, Token));
        Assert.True(await Leftovers.SettleAsync(location, "theirs.txt", false, Token));

        Assert.Empty(repository.Git("status", "--porcelain"));
    }

    // Changed on one branch, deleted on the other; the name must be taken literally.
    private static TestRepository DeletedOnOneSide(bool isDeletedByThem)
    {
        var repository = TestRepository.Create()
            .Commit("base", new TestFile(OddName, "base\n"), new TestFile(Menu, "soup\n"));
        repository.CheckoutNewBranch("other");
        ChangeOrDelete(repository, isDeletedByThem, "theirs\n");
        repository.Checkout("main");
        ChangeOrDelete(repository, !isDeletedByThem, "mine\n");

        return repository.MergeExpectingConflict("other");
    }

    private static void ChangeOrDelete(TestRepository repository, bool deletes, string content)
    {
        if (deletes)
        {
            repository.Delete(OddName).Git("commit", "-q", "-a", "-m", "delete");

            return;
        }

        repository.Commit("change", new TestFile(OddName, content));
    }

    private static string ShortStatus(TestRepository repository) =>
        repository.Git("-c", "core.quotepath=off", "status", "--porcelain").Replace("\"", string.Empty).TrimEnd('\n');

    private static TestRepository Base() =>
        TestRepository.Create()
            .Commit("base", new TestFile(Greeting, "hello\n"), new TestFile(Menu, "soup\n"));

    // A stash pop onto a commit that changed the same line: the stash is kept.
    private static TestRepository PoppedIntoConflict()
    {
        var repository = Base();
        repository.WriteFile(Greeting, "mine\n").Git("stash", "push", "-q");
        repository.Commit("theirs", new TestFile(Greeting, "committed\n"));
        repository.Git(["stash", "pop", "-q"], acceptedExitCodes: [1]);

        return repository;
    }

    // A newer entry without changes, written without touching the unmerged index (a stash cannot be pushed now).
    private static void StoreAnEmptyStash(TestRepository repository)
    {
        var index = repository.Git("commit-tree", "-m", "index", "-p", "HEAD", "HEAD^{tree}").Trim();
        var stash = repository.Git("commit-tree", "-m", "empty", "-p", "HEAD", "-p", index, "HEAD^{tree}").Trim();
        repository.Git("stash", "store", "-m", "empty", stash);
    }

    private static async Task<Leftover> ConflictsAsync(TestRepository repository)
    {
        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);
        var snapshot = await Status.ReadStatusAsync(location, false, UntrackedFilesMode.All, Token);

        return new Leftover(location, [.. snapshot.Entries.Where(entry => entry.Kind == StatusEntryKind.Unmerged)]);
    }

    private static string Hash(TestRepository repository, string revision) =>
        repository.Git("rev-parse", revision).Trim();

    private static string Read(TestRepository repository, string path) =>
        File.ReadAllText(Path.Combine(repository.WorkingTreePath, path));

    private sealed record Leftover(RepositoryLocation Location, List<StatusEntry> Conflicts);
}
