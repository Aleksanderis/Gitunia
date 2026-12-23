using System.Runtime.CompilerServices;

namespace Gitunia.Tests.Common;

/// <summary>
/// Gives the thread pool of a test process room for the tests that block it (#1621). xUnit runs up to 8 test
/// collections at once on pool threads, and many wait synchronously there (git in fixtures, a bounded wait for
/// background work). The pool starts with one thread per CPU and adds more only slowly, so on a 3-CPU runner the
/// background work a test waits for sat in the queue past its 10 s bound (osx-arm64, run 51344996408). The app has no
/// such callers, so only the tests raise the minimum. Linked into every test project by <c>tests/Directory.Build.props</c>.
/// </summary>
internal static class TestThreadPool
{
    private const int MinimumThreads = 32;

    [ModuleInitializer]
    internal static void Apply()
    {
        ThreadPool.GetMinThreads(out var workers, out var completionPorts);
        ThreadPool.SetMinThreads(Math.Max(workers, MinimumThreads), Math.Max(completionPorts, MinimumThreads));
    }
}
