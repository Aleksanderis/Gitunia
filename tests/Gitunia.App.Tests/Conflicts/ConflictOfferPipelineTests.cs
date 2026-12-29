using Gitunia.App.Tests.Fakes;
using Gitunia.Core.Conflicts;
using Gitunia.Core.Discard;
using Gitunia.Core.Prompts;
using Gitunia.Core.Keymap.Models;
using Gitunia.Core.Stash;
using Gitunia.Core.Status;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Panes;
using Gitunia.Core.Workspaces.Repositories;
using Gitunia.Git.Tests.Fixtures;
using Xunit;

namespace Gitunia.App.Tests.Conflicts;

// The offer and the discard of a conflicted file end to end, over a real repository.
[Trait("Os", "Independent")]
public class ConflictOfferPipelineTests
{
    private const string Greeting = "greeting.txt";
    private const string Gone = "gone.txt";

    [Fact]
    public async Task GivenAStashPopThatConflicts_WhenItEnds_ThenTheDialogSaysTheChangesAreStillInTheStash()
    {
        using var repository = Stashed();
        using var pipeline = await FeaturePipeline.OpenAsync(TestGit.Services, repository);
        pipeline.Dispatch(new TabCommand(pipeline.TabId, new FocusPaneCommand(PaneKind.Sidebar)));
        await pipeline.UntilAsync(() => !pipeline.Host.Workspace.FindTab(pipeline.TabId)!.Stashes.IsEmpty);
        var hash = pipeline.Host.Workspace.FindTab(pipeline.TabId)!.Stashes[0].CommitHash;

        pipeline.Dispatch(new StashApplyRequested(pipeline.TabId, hash, true));
        await pipeline.UntilAsync(() => pipeline.Prompt is not null);

        Assert.Equal(
            "Your local changes conflict with the new version in 1 file. They are also still in the stash.",
            pipeline.Prompt!.Context);
    }

    [Fact]
    public async Task GivenAConflictedFile_WhenDiscardingWithD_ThenItIsAsCommittedAndTheUndoNamesTheStash()
    {
        using var repository = Stashed();
        repository.Git(["stash", "pop", "-q"], acceptedExitCodes: [1]);
        using var pipeline = await AskToDiscardAsync(repository);

        Press(pipeline, "d");
        await pipeline.UntilAsync(() => pipeline.Statuses.Log.Latest is not null && !pipeline.IsBusy);

        var latest = pipeline.Statuses.Log.Latest!;
        var hash = repository.Git("rev-parse", "stash@{0}").Trim();
        Assert.Equal("Discarded your local changes to greeting.txt", latest.Text);
        Assert.Equal($"Restore: git restore --source={hash} -- \"greeting.txt\"", latest.Detail);
        Assert.Equal("committed\n", File.ReadAllText(Path.Combine(repository.WorkingTreePath, Greeting)));
        Assert.Equal(string.Empty, repository.Git("status", "--porcelain"));
    }

    [Fact]
    public async Task GivenTheFileWasResolvedWhileTheDialogWasOpen_WhenDIsPressed_ThenNothingIsDiscarded()
    {
        using var repository = Stashed();
        repository.Git(["stash", "pop", "-q"], acceptedExitCodes: [1]);
        using var pipeline = await AskToDiscardAsync(repository);
        repository.WriteFile(Greeting, "resolved\n").Git("add", Greeting);

        Press(pipeline, "d");
        await pipeline.UntilAsync(() => pipeline.Statuses.Log.Latest is not null && !pipeline.IsBusy);

        Assert.Equal(StatusSeverity.Warning, pipeline.Statuses.Log.Latest!.Severity);
        Assert.Contains("is not conflicted any more", pipeline.Statuses.Log.Latest.Text, StringComparison.Ordinal);
        Assert.Equal("resolved\n", File.ReadAllText(Path.Combine(repository.WorkingTreePath, Greeting)));
    }

    [Fact]
    public async Task GivenASquashMergeThatConflicts_WhenDiscarding_ThenTheDialogSaysTheCommitsKeepTheChanges()
    {
        using var repository = TestRepository.Create().Commit("base", new TestFile(Greeting, "hello\n"));
        repository.CheckoutNewBranch("other").Commit("theirs", new TestFile(Greeting, "theirs\n"));
        repository.Checkout("main").Commit("ours", new TestFile(Greeting, "ours\n"));
        repository.Git(["merge", "--squash", "other"], acceptedExitCodes: [1]);

        using var pipeline = await AskToDiscardAsync(repository);

        Assert.Contains("The merged commits still hold the incoming changes.", pipeline.Prompt!.Context,
            StringComparison.Ordinal);
        Assert.Null(pipeline.Prompt.Warning);
    }

    [Theory]
    [InlineData("k", "Kept and staged gone.txt, 1 conflict left")]
    [InlineData("d", "Deleted gone.txt, 1 conflict left")]
    public async Task GivenAMergeWithDeletedFiles_WhenResolvingFromTheGraph_ThenItIsSettledAndTheUndoBringsItBack(
        string key,
        string report)
    {
        using var repository = MergedWithDeletedFiles();
        var before = repository.Git("status", "--porcelain");
        using var pipeline = await FeaturePipeline.OpenAsync(TestGit.Services, repository);
        await pipeline.UntilAsync(() => pipeline.Host.Workspace.FindTab(pipeline.TabId)!.WorkingTree is not null);

        await ResolveAsync(pipeline, key);

        var latest = pipeline.Statuses.Log.Latest!;
        Assert.Equal(report, latest.Text);
        Assert.DoesNotContain(Gone, repository.Git("ls-files", "--unmerged"), StringComparison.Ordinal);
        Assert.Equal(key == "k", File.Exists(Path.Combine(repository.WorkingTreePath, Gone)));

        // The message detail holds the command that undoes it; run it as written.
        const string prefix = "Undo: git ";
        Assert.StartsWith(prefix, latest.Detail, StringComparison.Ordinal);
        foreach (var command in latest.Detail![prefix.Length..].Split(" && git "))
        {
            repository.Git(command.Replace("\"", string.Empty).Split(' '));
        }

        Assert.Equal(before, repository.Git("status", "--porcelain"));
        Assert.Equal("theirs\n", File.ReadAllText(Path.Combine(repository.WorkingTreePath, Gone)));
    }

    [Fact]
    public async Task GivenAMergeWithDeletedFiles_WhenEveryOneIsResolved_ThenTheMergeCanContinueAndTheGraphKeepsTheFocus()
    {
        using var repository = MergedWithDeletedFiles();
        using var pipeline = await FeaturePipeline.OpenAsync(TestGit.Services, repository);
        await pipeline.UntilAsync(() => pipeline.Host.Workspace.FindTab(pipeline.TabId)!.WorkingTree is not null);

        await ResolveAsync(pipeline, "d");
        await ResolveAsync(pipeline, "k");

        Assert.StartsWith(
            "Kept and staged kept.txt: all conflicts resolved",
            pipeline.Statuses.Log.Latest!.Text,
            StringComparison.Ordinal);
        Assert.Empty(repository.Git("ls-files", "--unmerged"));
        Assert.Equal(PaneKind.Graph, pipeline.Host.Workspace.FindTab(pipeline.TabId)!.View.FocusedPane);
    }

    [Fact]
    public async Task GivenTheFileWasResolvedWhileTheKeepOrDeleteDialogWasOpen_WhenDeleting_ThenItStays()
    {
        using var repository = MergedWithDeletedFiles();
        using var pipeline = await FeaturePipeline.OpenAsync(TestGit.Services, repository);
        await pipeline.UntilAsync(() => pipeline.Host.Workspace.FindTab(pipeline.TabId)!.WorkingTree is not null);
        pipeline.Dispatch(new ConflictOpenRequested(true, null));
        await pipeline.UntilAsync(() => pipeline.Prompt is not null);
        repository.Git("add", Gone);

        Press(pipeline, "d");
        await pipeline.UntilAsync(() => pipeline.Statuses.Log.Latest is not null && !pipeline.IsBusy);

        Assert.Equal(StatusSeverity.Warning, pipeline.Statuses.Log.Latest!.Severity);
        Assert.Contains("nothing was changed", pipeline.Statuses.Log.Latest.Text, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(repository.WorkingTreePath, Gone)));
    }

    private static async Task ResolveAsync(FeaturePipeline pipeline, string key)
    {
        var before = pipeline.Statuses.Log.Latest;
        pipeline.Dispatch(new ConflictOpenRequested(true, null));
        await pipeline.UntilAsync(() => pipeline.Prompt is not null);
        Press(pipeline, key);
        await pipeline.UntilAsync(() => pipeline.Statuses.Log.Latest != before && !pipeline.IsBusy);
    }

    // gone.txt is deleted by us and changed by them, kept.txt the other way round.
    private static TestRepository MergedWithDeletedFiles()
    {
        var repository = TestRepository.Create()
            .Commit("base", new TestFile(Gone, "base\n"), new TestFile("kept.txt", "base\n"));
        repository.CheckoutNewBranch("other").Commit("change", new TestFile(Gone, "theirs\n"));
        repository.Git("rm", "-q", "kept.txt");
        repository.Git("commit", "-q", "-m", "delete");
        repository.Checkout("main").Commit("change", new TestFile("kept.txt", "ours\n"));
        repository.Git("rm", "-q", Gone);
        repository.Git("commit", "-q", "-m", "delete");

        return repository.MergeExpectingConflict("other");
    }

    // A stash whose pop conflicts with the commit made after it.
    private static TestRepository Stashed()
    {
        var repository = TestRepository.Create().Commit("base", new TestFile(Greeting, "hello\n"));
        repository.WriteFile(Greeting, "mine\n").Git("stash", "push", "-q");

        return repository.Commit("theirs", new TestFile(Greeting, "committed\n"));
    }

    private static async Task<FeaturePipeline> AskToDiscardAsync(TestRepository repository)
    {
        var pipeline = await FeaturePipeline.OpenAsync(TestGit.Services, repository);
        pipeline.Dispatch(new TabCommand(pipeline.TabId, new OpenWorkingTreeCommand()));
        await pipeline.UntilAsync(() => pipeline.Host.Workspace.FindTab(pipeline.TabId)!.WorkingTree is not null);
        pipeline.Dispatch(new TabCommand(pipeline.TabId, new FocusPaneCommand(PaneKind.WorkingUnstaged)));

        pipeline.Dispatch(new DiscardRequested(pipeline.TabId));
        await pipeline.UntilAsync(() => pipeline.Prompt is not null);

        return pipeline;
    }

    private static void Press(FeaturePipeline pipeline, string key) =>
        pipeline.Dispatch(new PromptKeyPressedCommand(new KeyEvent(key)));
}
