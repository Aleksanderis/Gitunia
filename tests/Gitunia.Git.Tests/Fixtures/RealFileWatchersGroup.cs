using Xunit;

namespace Gitunia.Git.Tests.Fixtures;

/// <summary>
/// Tests that create real directory watches join this group and run one after another. The inotify limits are per user
/// (shared with the other test projects), so watcher tests running side by side could use them up, the watcher fell back
/// to polling by design and the test waited for state that never came (#1398). Tests that count the inotify instances of
/// the process rely on it too.
/// </summary>
[CollectionDefinition(Name)]
public sealed class RealFileWatchersGroup
{
    public const string Name = "Real file watchers";
}
