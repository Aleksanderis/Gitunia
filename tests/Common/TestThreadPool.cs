using System.Runtime.CompilerServices;

namespace Gitunia.Tests.Common;

/// <summary>
/// Gives the thread pool of a test process room for the tests that block it (#1621). xUnit runs up to 8 test
/// collections at once on pool threads, and many wait synchronously there (git in fixtures, a bounded wait for
/// background work). The pool starts with one thread per CPU and adds more only slowly, so on a 3-CPU runner the
/// background work waits in its queue: measured on 2 CPUs, up to 2.8 s, and at most 110 ms with this minimum. That is
/// the likely reason a 10 s bound ran out on the 3-CPU osx-arm64 runner (run 51344996408). Linked into every test
/// project by <c>tests/Directory.Build.props</c>.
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
