using Gitunia.App.DiffPane;
using Gitunia.Core.DiffPane;
using Gitunia.Git.Diff.Models;
using Xunit;

namespace Gitunia.App.Tests.DiffPane;

[Trait("Os", "Platform")]
public sealed class RepoViewStoreTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"gitunia-repo-view-{Guid.NewGuid():N}");
    private readonly string _first = Path.Combine(Path.GetTempPath(), "first", ".git");
    private readonly string _second = Path.Combine(Path.GetTempPath(), "second", ".git");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void GivenNoFile_WhenResolving_ThenTheDefaultsApply()
    {
        using var store = new RepoViewStore(_directory, new DiffViewPrefs(DiffOptions.Default, Wrap: true));

        Assert.True(store.Resolve(_first).Wrap);
        Assert.True(store.OverridesOf(_first).IsEmpty);
        Assert.False(File.Exists(Path.Combine(_directory, RepoViewStore.FileName)));
    }

    [Fact]
    public void GivenAChangeInOneRepository_WhenAnotherResolves_ThenOnlyTheFirstDiffers()
    {
        using var store = new RepoViewStore(_directory, new DiffViewPrefs(DiffOptions.Default, Wrap: true));
        new DiffViewMemory(store, _first).RememberWrap(false);

        Assert.False(store.Resolve(_first).Wrap);
        Assert.True(store.Resolve(_second).Wrap);
        Assert.True(store.WaitForWrites(Wait));
    }

    [Fact]
    public void GivenARememberedChange_WhenTheStoreIsCreatedAgain_ThenTheChangeComesBack()
    {
        using (var store = new RepoViewStore(_directory))
        {
            var memory = new DiffViewMemory(store, _first);
            memory.RememberWrap(true);
            memory.RememberSplit(true);
            memory.RememberOptions(new DiffOptions(9, true, true));
            Assert.True(store.WaitForWrites(Wait));
        }

        var text = File.ReadAllText(Path.Combine(_directory, RepoViewStore.FileName));
        Assert.Contains("\"wrap\": true", text, StringComparison.Ordinal);
        Assert.DoesNotContain("isEmpty", text, StringComparison.OrdinalIgnoreCase);
        Assert.False(File.Exists(Path.Combine(_directory, "config.json")));
        using var restarted = new RepoViewStore(_directory);

        var prefs = restarted.Resolve(_first);
        Assert.True(prefs.Wrap);
        Assert.True(prefs.Split);
        Assert.Equal(new DiffOptions(9, true, true), prefs.Options);
        Assert.Equal(DiffViewPrefs.Default, restarted.Resolve(_second));
    }

    [Fact]
    public void GivenARememberedChange_WhenTheDefaultsChangeLater_ThenWhatWasNeverChangedFollowsThem()
    {
        using var store = new RepoViewStore(_directory);
        new DiffViewMemory(store, _first).RememberWrap(false);

        store.Defaults = new DiffViewPrefs(new DiffOptions(8), Wrap: true, Split: true);

        var prefs = store.Resolve(_first);
        Assert.False(prefs.Wrap);
        Assert.True(prefs.Split);
        Assert.Equal(8, prefs.Options.ContextLines);
        Assert.True(store.WaitForWrites(Wait));
    }

    [Fact]
    public void GivenARememberedChange_WhenReset_ThenTheRepositoryFollowsTheDefaultsAndTheEntryIsGone()
    {
        using var store = new RepoViewStore(_directory);
        var memory = new DiffViewMemory(store, _first);
        memory.RememberWrap(true);

        memory.Reset();

        Assert.Equal(DiffViewPrefs.Default, memory.Current);
        Assert.True(store.WaitForWrites(Wait));
        using var restarted = new RepoViewStore(_directory);
        Assert.True(restarted.OverridesOf(_first).IsEmpty);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    [InlineData("""{ "version": 99, "repositories": { "x": { "wrap": true } } }""")]
    [InlineData("""{ "version": 1, "repositories": { "x": { "wrap": "yes" } } }""")]
    public void GivenAnUnreadableFile_WhenResolving_ThenTheDefaultsApplyAndAChangeStillSaves(string content)
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, RepoViewStore.FileName), content);
        using var store = new RepoViewStore(_directory);

        Assert.Equal(DiffViewPrefs.Default, store.Resolve("x"));
        new DiffViewMemory(store, "x").RememberSplit(true);

        Assert.True(store.WaitForWrites(Wait));
        using var restarted = new RepoViewStore(_directory);
        Assert.True(restarted.Resolve("x").Split);
    }

    [Fact]
    public void GivenAStateDirectoryThatCannotBeWritten_WhenRemembering_ThenNothingThrowsAndTheChangeStaysInMemory()
    {
        var blocker = Path.Combine(Path.GetTempPath(), $"gitunia-blocker-{Guid.NewGuid():N}");
        File.WriteAllText(blocker, string.Empty);
        try
        {
            using var store = new RepoViewStore(Path.Combine(blocker, "state"));

            new DiffViewMemory(store, _first).RememberWrap(true);

            Assert.True(store.WaitForWrites(Wait));
            Assert.True(store.Resolve(_first).Wrap);
        }
        finally
        {
            File.Delete(blocker);
        }
    }
}
