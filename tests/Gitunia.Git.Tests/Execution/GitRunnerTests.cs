using System.Diagnostics;
using System.Text;
using Gitunia.Git.Execution;
using Gitunia.Git.Execution.Exceptions;
using Gitunia.Git.Tests.Fixtures;
using Xunit;

namespace Gitunia.Git.Tests.Execution;

[Trait("Os", "Platform")]
public sealed class GitRunnerTests : IDisposable
{
    private const int GitFatalExitCode = 128;

    private static readonly string[] BigDiff = ["diff", "--no-index", "empty.txt", "big.txt"];

    private static readonly string AnyDirectory = Path.GetTempPath();

    // The runner's timer also covers process start-up, which can exceed a few hundred ms under CPU load; the fake must have recorded its id before the kill.
    private static readonly TimeSpan KillTimeout = TimeSpan.FromSeconds(OperatingSystem.IsWindows() ? 2 : 1);

    private static readonly TimeSpan CancelDelayWithoutProcessId = TimeSpan.FromMilliseconds(300);
    // Windows keeps the wide margins of #634 (slow start-up on small runners); Unix runs the short ones.
    private static readonly TimeSpan SlowConsumerTimeout =
        TimeSpan.FromMilliseconds(OperatingSystem.IsWindows() ? 1500 : 1000);

    private static readonly TimeSpan SlowConsumerDelay =
        TimeSpan.FromMilliseconds(OperatingSystem.IsWindows() ? 3000 : 1500);

    // Idle limit of a call whose stderr callback blocks; it covers process start-up, so Windows gets a wide margin.
    private static readonly TimeSpan CallbackTimeout = TimeSpan.FromSeconds(OperatingSystem.IsWindows() ? 5 : 2);

    private static readonly TimeSpan EarlyEndWindow = TimeSpan.FromSeconds(1);

    // The fake's background child lives about ten seconds; the grace period is 1.5 s and the cut may wait up to 2 s
    // more for a busy thread pool (the limit only tells "ended at the grace" from "waited for the child").
    private static readonly TimeSpan BackgroundChildLimit = TimeSpan.FromSeconds(8);

    // Around the runner's 1.5 s drain grace (up to 3.5 s with the pool deferral); only used to word a failure message.
    private static readonly TimeSpan GraceWindowStart = TimeSpan.FromSeconds(1.4);

    private static readonly TimeSpan GraceWindowEnd = TimeSpan.FromSeconds(4);

    // The chatty child writes for ten seconds; the absolute bound after the exit is 5 s.
    private static readonly TimeSpan ChattyChildLimit = TimeSpan.FromSeconds(8);

    // Only bounds a hang.
    private static readonly TimeSpan SignalGuardTimeout = TimeSpan.FromSeconds(30);

    // Cancelled from a git output callback, so it is a field rather than a local the callback captures.
    private CancellationTokenSource? _callbackCancellation;

    [Fact]
    public async Task GivenRealGit_WhenAskingVersion_ThenOutputIsCaptured()
    {
        var runner = new GitRunner();

        var result = await runner.RunGlobalAsync(["--version"], cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        Assert.StartsWith("git version", result.StandardOutputText);
    }

    [Fact]
    public async Task GivenFailingProcess_WhenRunning_ThenTypedErrorCarriesExitCodeAndStderr()
    {
        using var fake = FakeGitExecutable.Failing(3, "boom");

        var error = await Assert.ThrowsAsync<GitCommandFailedException>(
            () => RunnerFor(fake).RunAsync(AnyDirectory, ["status"], cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(3, error.ExitCode);
        Assert.Contains("boom", error.StandardError);
    }

    [Fact]
    public async Task GivenAcceptedExitCode_WhenRunning_ThenNoError()
    {
        using var fake = FakeGitExecutable.Failing(1, "differences");

        var result = await RunnerFor(fake).RunAsync(
            AnyDirectory,
            ["diff"],
            new GitRunOptions(AcceptedExitCodes: [1]),
            TestContext.Current.CancellationToken);

        Assert.Equal(1, result.ExitCode);
    }

    [Fact]
    public async Task GivenCarriageReturnProgress_WhenRunning_ThenEverySegmentIsReportedAndStderrIsKept()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The fake prints with sh.");
        using var fake = FakeGitExecutable.Create("printf 'a 1%%\\ra 2%%\\nb' >&2", "rem");
        var segments = new List<string>();

        var result = await RunnerFor(fake).RunAsync(
            AnyDirectory,
            ["fetch"],
            new GitRunOptions(OnStandardErrorLine: segments.Add),
            TestContext.Current.CancellationToken);

        Assert.Equal(["a 1%", "a 2%", "b"], segments);
        Assert.Equal("a 1%\ra 2%\nb", result.StandardError);
    }

    [Fact]
    public async Task GivenMultiByteStderrLargerThanOneRead_WhenRunning_ThenNoCharacterIsSplitOrLost()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The fake prints with sh.");
        const int lineCount = 5000;
        using var fake = FakeGitExecutable.Create(
            $"i=0; while [ $i -lt {lineCount} ]; do echo 'ž' >&2; i=$((i+1)); done",
            "rem");

        var result = await RunnerFor(fake).RunAsync(
            AnyDirectory,
            ["fetch"],
            new GitRunOptions(OnStandardErrorLine: _ => { }),
            TestContext.Current.CancellationToken);

        Assert.Equal(lineCount, result.StandardError.Count(character => character == 'ž'));
        Assert.DoesNotContain('�', result.StandardError);
    }

    [Fact]
    public async Task GivenStderrKeepsArriving_WhenRunningLongerThanTheTimeout_ThenItIsNotTimedOut()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The fake prints with sh.");
        using var fake = FakeGitExecutable.Create(
            "i=0; while [ $i -lt 8 ]; do echo x >&2; sleep 0.2; i=$((i+1)); done",
            "rem");

        var result = await RunnerFor(fake).RunAsync(
            AnyDirectory,
            ["fetch"],
            new GitRunOptions(Timeout: TimeSpan.FromSeconds(1), OnStandardErrorLine: _ => { }),
            TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
    }

    [Fact]
    public async Task GivenStderrGoesQuiet_WhenTheIdleLimitElapses_ThenTimeoutErrorAndProcessKilled()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The fake prints with sh.");
        using var fake = FakeGitExecutable.Create("echo x >&2\nsleep 30", "rem");

        await Assert.ThrowsAsync<GitTimeoutException>(
            () => RunnerFor(fake).RunAsync(
                AnyDirectory,
                ["fetch"],
                new GitRunOptions(Timeout: KillTimeout, OnStandardErrorLine: _ => { }),
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GivenSlowProcess_WhenTimeoutElapses_ThenTimeoutErrorAndProcessKilled()
    {
        var marker = MarkerPath();
        using var fake = FakeGitExecutable.SleepingThenMarking(marker);

        await Assert.ThrowsAsync<GitTimeoutException>(
            () => RunnerFor(fake).RunAsync(
                AnyDirectory,
                ["fetch"],
                new GitRunOptions(Timeout: OperatingSystem.IsWindows() ? CancelDelayWithoutProcessId : KillTimeout),
                TestContext.Current.CancellationToken));

        await AssertNeverMarkedAsync(marker);
    }

    [Fact]
    public async Task GivenSlowProcess_WhenCancelled_ThenOperationCancelledAndProcessKilled()
    {
        var marker = MarkerPath();
        using var fake = FakeGitExecutable.SleepingThenMarking(marker);
        using var recorded = ProcessIdSignal.Watch(marker);
        using var source = new CancellationTokenSource();
        var run = RunnerFor(fake).RunAsync(AnyDirectory, ["fetch"], cancellationToken: source.Token);

        if (OperatingSystem.IsWindows())
        {
            // The cmd script cannot record its process id, so the cancellation is timed instead.
            source.CancelAfter(CancelDelayWithoutProcessId);
        }
        else
        {
            await recorded.Recorded.WaitAsync(SignalGuardTimeout, TestContext.Current.CancellationToken);
            await source.CancelAsync();
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);

        await AssertNeverMarkedAsync(marker);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GivenAStderrCallbackStillRunning_WhenCancelledOrTimedOut_ThenTheCallEndsOnlyAfterIt(bool isTimeout)
    {
        using var fake = FakeGitExecutable.Create(
            "printf 'a\\nb\\nc\\n' >&2\nsleep 30",
            "echo a 1>&2\r\nping -n 30 127.0.0.1 >nul");
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var callback = new BlockingLineCallback();
        var options = new GitRunOptions(OnStandardErrorLine: callback.Report);
        if (isTimeout)
        {
            options = options with { Timeout = CallbackTimeout };
        }

        var run = RunnerFor(fake).RunAsync(AnyDirectory, ["fetch"], options, source.Token);
        await callback.Entered.WaitAsync(SignalGuardTimeout, TestContext.Current.CancellationToken);
        if (!isTimeout)
        {
            await source.CancelAsync();
        }

        // A call that does not wait for the callback ends well within this window.
        var window = isTimeout ? CallbackTimeout + EarlyEndWindow : EarlyEndWindow;
        var first = await Task.WhenAny(run, Task.Delay(window, TestContext.Current.CancellationToken));
        callback.Release();
        var exception = await Record.ExceptionAsync(() => run);
        var reportedAtTheThrow = callback.Count;

        Assert.NotSame(run, first);
        Assert.IsAssignableFrom(isTimeout ? typeof(GitTimeoutException) : typeof(OperationCanceledException), exception);
        await Task.Delay(EarlyEndWindow, TestContext.Current.CancellationToken);
        Assert.Equal(reportedAtTheThrow, callback.Count);
    }

    [Fact]
    public async Task GivenMissingExecutable_WhenRunning_ThenNotFoundError()
    {
        var runner = new GitRunner(new GitRunnerOptions(Path.Combine(AnyDirectory, $"gitunia-no-such-git-{Guid.NewGuid().ToString("N")}")));

        await Assert.ThrowsAsync<GitNotFoundException>(
            () => runner.RunAsync(AnyDirectory, ["status"], cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GivenMissingRepositoryFolder_WhenRunning_ThenCommandFailedNotGitNotFound()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"gitunia-missing-{Guid.NewGuid().ToString("N")}");
        var runner = new GitRunner();

        var error = await Assert.ThrowsAsync<GitCommandFailedException>(
            () => runner.RunAsync(missing, ["status"], cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(GitFatalExitCode, error.ExitCode);
    }

    [Fact]
    public async Task GivenExecutableThatCannotBeRun_WhenRunning_ThenStartFailedErrorWithNativeMessage()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A file without the execute bit is a Unix notion.");
        var directory = Path.Combine(Path.GetTempPath(), $"gitunia-noexec-{Guid.NewGuid().ToString("N")}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "git");
            await File.WriteAllTextAsync(path, "#!/bin/sh\n", TestContext.Current.CancellationToken);
            var runner = new GitRunner(new GitRunnerOptions(path));

            var error = await Assert.ThrowsAsync<GitStartFailedException>(
                () => runner.RunAsync(AnyDirectory, ["status"], cancellationToken: TestContext.Current.CancellationToken));

            Assert.Contains(error.InnerException!.Message, error.Message);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task GivenTooLongArgument_WhenRunning_ThenStartFailedErrorNotNotFound()
    {
        using var fake = FakeGitExecutable.Create("exit 0", "rem");
        var tooLong = new string('a', 3_000_000);

        await Assert.ThrowsAsync<GitStartFailedException>(
            () => RunnerFor(fake).RunAsync(AnyDirectory, ["log", tooLong], cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public void GivenKillThatThrowsAggregate_WhenKillingQuietly_ThenNothingEscapes()
    {
        ProcessKiller.KillQuietly(() => throw new AggregateException(new InvalidOperationException("child")));
    }

    [Fact]
    public async Task GivenOutputProcess_WhenStreaming_ThenChunksConcatenateToOutput()
    {
        using var fake = FakeGitExecutable.Printing("hello");
        var collected = new List<byte>();

        await foreach (var chunk in RunnerFor(fake).StreamAsync(AnyDirectory, ["log"], cancellationToken: TestContext.Current.CancellationToken))
        {
            collected.AddRange(chunk.Span);
        }

        Assert.Equal("hello", Encoding.UTF8.GetString([.. collected]));
    }

    [Fact]
    public async Task GivenFailingProcess_WhenStreaming_ThenErrorSurfacesAfterEnumeration()
    {
        using var fake = FakeGitExecutable.Failing(2, "bad");

        await Assert.ThrowsAsync<GitCommandFailedException>(async () =>
        {
            await foreach (var unused in RunnerFor(fake).StreamAsync(AnyDirectory, ["log"], cancellationToken: TestContext.Current.CancellationToken))
            {
                Assert.False(unused.IsEmpty);
            }
        });
    }

    // The idle timer also covers process start-up before the first chunk, so the timeout keeps a margin
    // over a loaded machine's start time.
    [Fact]
    public async Task GivenStalledStream_WhenIdleTimeoutElapses_ThenTimeoutAfterFirstChunk()
    {
        using var fake = FakeGitExecutable.PrintingThenSleeping("first");
        var chunks = 0;

        await Assert.ThrowsAsync<GitTimeoutException>(async () =>
        {
            await foreach (var unused in RunnerFor(fake).StreamAsync(
                AnyDirectory,
                ["log"],
                new GitRunOptions(Timeout: TimeSpan.FromSeconds(OperatingSystem.IsWindows() ? 8 : 1)),
                TestContext.Current.CancellationToken))
            {
                chunks += unused.Length > 0 ? 1 : 0;
            }
        });

        Assert.Equal(1, chunks);
    }

    [Fact]
    public async Task GivenStream_WhenConsumerStopsEarly_ThenProcessIsKilled()
    {
        var marker = MarkerPath();
        using var fake = FakeGitExecutable.SleepingThenMarking(marker);

        await foreach (var unused in RunnerFor(fake).StreamAsync(AnyDirectory, ["log"], cancellationToken: TestContext.Current.CancellationToken))
        {
            Assert.False(unused.IsEmpty);
            break;
        }

        await AssertNeverMarkedAsync(marker);
    }

    // git -C makes the directory git's working directory, which Windows does not let go until the killed process has ended.
    [Fact]
    public async Task GivenAStreamingGitInADirectory_WhenCancelled_ThenTheDirectoryCanBeRemovedAtOnce()
    {
        var directory = await DirectoryWithABigDiffAsync();
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            // The first chunk leaves git blocked on a full pipe.
            await foreach (var unused in IsolatedGit.CreateRunner().StreamAsync(directory, BigDiff, cancellationToken: source.Token))
            {
                await source.CancelAsync();
            }
        });

        Directory.Delete(directory, recursive: true);
    }

    [Fact]
    public async Task GivenARunningGitInADirectory_WhenCancelled_ThenTheDirectoryCanBeRemovedAtOnce()
    {
        var directory = await DirectoryWithABigDiffAsync();
        _callbackCancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        // The first trace line comes before git has read the files, so it is still running when cancelled.
        var options = new GitRunOptions(
            Environment: new Dictionary<string, string?> { ["GIT_TRACE"] = "1" },
            OnStandardErrorLine: _ => _callbackCancellation.Cancel());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => IsolatedGit.CreateRunner().RunAsync(directory, BigDiff, options, _callbackCancellation.Token));

        Directory.Delete(directory, recursive: true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GivenACancelledToken_WhenCallingGit_ThenNoProcessStarts(bool isStreaming)
    {
        var runner = IsolatedGit.CreateRunner();
        var cancelled = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            if (!isStreaming)
            {
                await runner.RunAsync(AnyDirectory, ["status"], cancellationToken: cancelled);

                return;
            }

            await foreach (var unused in runner.StreamAsync(AnyDirectory, ["log"], cancellationToken: cancelled))
            {
                Assert.Fail("No output is expected.");
            }
        });

        Assert.Equal(0, runner.StartedCount);
    }

    [Fact]
    public async Task GivenSlowConsumer_WhenHandlingChunkLongerThanTimeout_ThenNoTimeout()
    {
        using var fake = FakeGitExecutable.Printing("data");
        var collected = 0;

        await foreach (var chunk in RunnerFor(fake).StreamAsync(
            AnyDirectory,
            ["log"],
            new GitRunOptions(Timeout: SlowConsumerTimeout),
            TestContext.Current.CancellationToken))
        {
            // Intrinsic wait: the consumer must be slower than the runner's timeout for the test to mean anything.
            // The timeout also covers the wait for the child's first output, so it stays well above a loaded
            // machine's start time (#634).
            await Task.Delay(SlowConsumerDelay, TestContext.Current.CancellationToken);
            collected += chunk.Length;
        }

        Assert.Equal(4, collected);
    }

    [Fact]
    public async Task GivenRepositoryPathAndReadOnly_WhenRunning_ThenGitReceivesExplicitPathQuotepathAndNoOptionalLocks()
    {
        using var fake = FakeGitExecutable.EchoingArgumentsAndLocks();

        var result = await RunnerFor(fake).RunAsync(
            AnyDirectory,
            ["status"],
            new GitRunOptions(ReadOnly: true),
            TestContext.Current.CancellationToken);

        var text = result.StandardOutputText;
        Assert.Contains("-C", text);
        Assert.Contains(AnyDirectory, text);
        Assert.Contains("core.quotepath=off", text);
        Assert.Contains("status", text);
        Assert.Contains("LOCKS=0", text);
    }

    [Fact]
    public async Task GivenNotReadOnly_WhenRunning_ThenOptionalLocksUnset()
    {
        using var fake = FakeGitExecutable.EchoingArgumentsAndLocks();

        var result = await RunnerFor(fake).RunAsync(AnyDirectory, ["status"], cancellationToken: TestContext.Current.CancellationToken);

        Assert.Contains("LOCKS=", result.StandardOutputText);
        Assert.DoesNotContain("LOCKS=0", result.StandardOutputText);
    }

    [Fact]
    public async Task GivenEnvironmentOverride_WhenRunning_ThenProcessSeesIt()
    {
        using var fake = FakeGitExecutable.Create("printf '%s|%s' \"$GIT_TERMINAL_PROMPT\" \"$GITUNIA_PROBE\"", "<nul set /p =\"%GIT_TERMINAL_PROMPT%|%GITUNIA_PROBE%\"");
        var runner = new GitRunner(new GitRunnerOptions(fake.ExecutablePath, EnvironmentOverrides: new Dictionary<string, string?> { ["GITUNIA_PROBE"] = "yes" }));

        var result = await runner.RunAsync(AnyDirectory, ["status"], cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("0|yes", result.StandardOutputText);
    }

    [Fact]
    public async Task GivenDefaultOptions_WhenCommandExitsWithOne_ThenItThrows()
    {
        using var testRepository = TestRepositories.Linear(1);
        var runner = new GitRunner();

        await Assert.ThrowsAsync<GitCommandFailedException>(() => runner.RunAsync(testRepository.WorkingTreePath, ["config", "--get", "no.such.key"], null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GivenAcceptedExitCode_WhenCommandExitsWithOne_ThenItReturnsTheResult()
    {
        using var testRepository = TestRepositories.Linear(1);
        var runner = new GitRunner();

        var result = await runner.RunAsync(testRepository.WorkingTreePath, ["config", "--get", "no.such.key"], GitRunOptions.ReadOnlyRunAllowingNoMatch, TestContext.Current.CancellationToken);

        Assert.Equal(GitRunOptions.NoMatchExitCode, result.ExitCode);
    }

    [Fact]
    public async Task GivenBackgroundChildHoldsPipes_WhenGitExits_ThenRunReturnsAfterGraceNotTimeout()
    {
        using var fake = FakeGitExecutable.PrintingWithBackgroundChild("done");
        var clock = Stopwatch.StartNew();

        var result = await RunnerFor(fake).RunAsync(
            AnyDirectory,
            ["commit"],
            new GitRunOptions(Timeout: TimeSpan.FromSeconds(60)),
            TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        AssertOutputDelivered(result.StandardOutputText, clock.Elapsed);
        Assert.True(clock.Elapsed < BackgroundChildLimit, $"took {clock.Elapsed}");
    }

    [Fact]
    public async Task GivenBackgroundChildHoldsPipes_WhenGitExitsWithStderrCallback_ThenRunReturnsAfterGrace()
    {
        using var fake = FakeGitExecutable.PrintingWithBackgroundChild("done");
        var clock = Stopwatch.StartNew();

        var result = await RunnerFor(fake).RunAsync(
            AnyDirectory,
            ["fetch"],
            new GitRunOptions(Timeout: TimeSpan.FromSeconds(60), OnStandardErrorLine: _ => { }),
            TestContext.Current.CancellationToken);

        Assert.Equal(0, result.ExitCode);
        AssertOutputDelivered(result.StandardOutputText, clock.Elapsed);
        Assert.True(clock.Elapsed < BackgroundChildLimit, $"took {clock.Elapsed}");
    }

    [Fact]
    public async Task GivenBackgroundChildHoldsPipes_WhenGitExits_ThenStreamEndsAfterGraceNotTimeout()
    {
        using var fake = FakeGitExecutable.PrintingWithBackgroundChild("done");
        var collected = new List<byte>();
        var clock = Stopwatch.StartNew();

        await foreach (var chunk in RunnerFor(fake).StreamAsync(
            AnyDirectory,
            ["log"],
            new GitRunOptions(Timeout: TimeSpan.FromSeconds(60)),
            TestContext.Current.CancellationToken))
        {
            collected.AddRange(chunk.Span);
        }

        AssertOutputDelivered(Encoding.UTF8.GetString([.. collected]), clock.Elapsed);
        Assert.True(clock.Elapsed < BackgroundChildLimit, $"took {clock.Elapsed}");
    }

    [Fact]
    public async Task GivenChattyBackgroundChild_WhenGitExits_ThenRunReturnsAtTheAbsoluteBoundWithOutputSoFar()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The fake prints with sh.");
        using var fake = FakeGitExecutable.Create(
            "printf '%s' 'done'\n(i=0; while [ $i -lt 100 ]; do printf x; sleep 0.1; i=$((i+1)); done) &",
            "rem");
        var clock = Stopwatch.StartNew();

        var result = await RunnerFor(fake).RunAsync(
            AnyDirectory,
            ["commit"],
            new GitRunOptions(Timeout: TimeSpan.FromSeconds(60)),
            TestContext.Current.CancellationToken);

        Assert.StartsWith("done", result.StandardOutputText);
        Assert.True(clock.Elapsed < ChattyChildLimit, $"took {clock.Elapsed}");
    }

    [Fact]
    public async Task GivenGitExitedWithOutputInPipe_WhenRunIsSlowToRead_ThenNoOutputIsLost()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The fake prints with sh.");
        using var fake = FakeGitExecutable.Create("yes x | head -c 200000\nsleep 10 &", "rem");

        var result = await RunnerFor(fake).RunAsync(
            AnyDirectory,
            ["log"],
            new GitRunOptions(Timeout: TimeSpan.FromSeconds(60)),
            TestContext.Current.CancellationToken);

        Assert.Equal(200000, result.StandardOutput.Length);
    }

    [Fact]
    public async Task GivenGitExitedWithOutputInPipe_WhenConsumerIsSlowerThanGrace_ThenNoOutputIsLost()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The fake prints with sh.");
        using var fake = FakeGitExecutable.Create("yes x | head -c 200000", "rem");
        var total = 0;

        await foreach (var chunk in RunnerFor(fake).StreamAsync(
            AnyDirectory,
            ["log"],
            new GitRunOptions(Timeout: TimeSpan.FromSeconds(60)),
            TestContext.Current.CancellationToken))
        {
            total += chunk.Length;
            await Task.Delay(TimeSpan.FromMilliseconds(2500), TestContext.Current.CancellationToken);
        }

        Assert.Equal(200000, total);
    }

    // Output git wrote before it exited must arrive. When it does not (windows-x64 flake, #1340: empty output after
    // about the grace period), the message says what the run looked like.
    private static void AssertOutputDelivered(string actual, TimeSpan elapsed)
    {
        var text = actual.Trim();
        var nearGrace = elapsed >= GraceWindowStart && elapsed <= GraceWindowEnd;
        var hint = nearGrace ? "consistent with a read cut at the drain grace" : "not near the drain grace";
        ThreadPool.GetMinThreads(out var minimum, out _);
        ThreadPool.GetAvailableThreads(out var available, out _);

        Assert.True(
            text == "done",
            $"Expected \"done\", got \"{text}\" after {elapsed} ({hint}). Pool after the run: "
            + $"{ThreadPool.ThreadCount} threads (minimum {minimum}, {available} available), "
            + $"{ThreadPool.PendingWorkItemCount} queued, {Environment.ProcessorCount} CPUs.");
    }

    private static GitRunner RunnerFor(FakeGitExecutable fake) => new(new GitRunnerOptions(fake.ExecutablePath));

    // Larger than a pipe buffer; no repository, so nothing in the directory is read-only.
    private static async Task<string> DirectoryWithABigDiffAsync()
    {
        var directory = Directory.CreateTempSubdirectory("gitunia-killed-").FullName;
        await File.WriteAllTextAsync(Path.Combine(directory, "big.txt"), new string('\n', 4 * 1024 * 1024), TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(directory, "empty.txt"), string.Empty, TestContext.Current.CancellationToken);

        return directory;
    }

    private static string MarkerPath() => Path.Combine(Path.GetTempPath(), $"gitunia-marker-{Guid.NewGuid().ToString("N")}");

    private static async Task AssertNeverMarkedAsync(string marker)
    {
        // The fake would write the marker after its sleep (30 seconds on Unix) had the process survived; wait for its exit rather than for the clock.
        if (OperatingSystem.IsWindows())
        {
            // The cmd script cannot record its process id, so the only option is to outwait it.
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
        else if (!File.Exists($"{marker}.pid"))
        {
            Assert.Fail("the fake never recorded its process id");
        }
        else if (int.TryParse((await File.ReadAllTextAsync($"{marker}.pid")).Trim(), out var processId))
        {
            try
            {
                using var process = Process.GetProcessById(processId);
                Assert.True(process.WaitForExit(TimeSpan.FromSeconds(30)), "the process was not killed");
            }
            catch (ArgumentException)
            {
                // Already gone.
            }
        }

        Assert.False(File.Exists(marker), "the process was not killed");
    }

    public void Dispose() => _callbackCancellation?.Dispose();

    // Blocks in the first reported line until released, as a slow progress consumer would.
    private sealed class BlockingLineCallback
    {
        private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _count;

        public Task Entered => _entered.Task;

        public int Count => Volatile.Read(ref _count);

        public void Report(string line)
        {
            Interlocked.Increment(ref _count);
            _entered.TrySetResult();
            _released.Task.Wait(SignalGuardTimeout);
        }

        public void Release() => _released.TrySetResult();
    }
}
