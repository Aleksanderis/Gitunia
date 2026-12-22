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
public class ConflictLeftoversTests
{
    private const string Greeting = "greeting.txt";
    private const string Menu = "menu.txt";

    // A space and glob characters: the path must be taken literally.
    private const string OddName = "a [1] *.txt";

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

        var restored = await Leftovers.RestoreCommittedAsync(location, OddName, Token);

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

        var restored = await Leftovers.RestoreCommittedAsync(location, Greeting, Token);

        Assert.Equal(ConflictKind.DeletedByUs, Assert.Single(conflicts).Conflict);
        Assert.True(restored);
        Assert.False(File.Exists(Path.Combine(repository.WorkingTreePath, Greeting)));
        Assert.Equal(string.Empty, repository.Git("status", "--porcelain"));
    }

    [Fact]
    public async Task GivenAFileThatIsNotConflicted_WhenRestoring_ThenNothingChanges()
    {
        using var repository = Base();
        repository.WriteFile(Greeting, "edited\n");
        var location = await Discovery.DiscoverAsync(repository.WorkingTreePath, Token);

        var restored = await Leftovers.RestoreCommittedAsync(location, Greeting, Token);

        Assert.False(restored);
        Assert.Equal("edited\n", Read(repository, Greeting));
    }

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
