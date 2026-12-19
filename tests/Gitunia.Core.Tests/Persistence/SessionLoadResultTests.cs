using System.Collections.Immutable;
using Gitunia.Core.Persistence;
using Gitunia.Core.Workspaces;
using Gitunia.Core.Workspaces.Tabs;
using Gitunia.Git.Repositories.Models;
using Xunit;

namespace Gitunia.Core.Tests.Persistence;

[Trait("Os", "Independent")]
public class SessionLoadResultTests
{
    [Fact]
    public void GivenARestoredSession_WhenDroppingTheTabs_ThenRecentsAndPinsStayAndTabsDraftsAndEffectsGo()
    {
        var location = new RepositoryLocation("/repositories/a", "/repositories/a/.git", "/repositories/a/.git", false, false);
        var opened = WorkspaceReducer.Reduce(Workspace.Empty, new OpenRepositoryCommand(location));
        var workspace = opened.Workspace with { Pins = ["/repositories/pinned"] };
        var loaded = new SessionLoadResult(
            new WorkspaceUpdate(workspace, opened.Effects),
            SessionLoadStatus.Restored,
            "notice")
        {
            Drafts = new Dictionary<TabId, SessionDraft> { [workspace.Tabs[0].Id] = new("draft", false, false) }
                .ToImmutableDictionary(),
        };

        var result = loaded.WithoutTabs();

        Assert.Empty(result.Update.Workspace.Tabs);
        Assert.Null(result.Update.Workspace.ActiveTabId);
        Assert.Empty(result.Update.Effects);
        Assert.Empty(result.Drafts);
        Assert.Equal(workspace.Recents, result.Update.Workspace.Recents);
        Assert.Equal(["/repositories/pinned"], result.Update.Workspace.Pins);
        Assert.Equal("notice", result.Detail);
    }
}
