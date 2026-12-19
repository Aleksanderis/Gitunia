namespace Gitunia.Git.Watching;

/// <summary>
/// The per-user inotify watch limit on Linux. Opt-in watching takes one watch per directory, so a tab must stay far
/// below it to leave watches for other tabs and programs.
/// </summary>
public static class InotifyLimit
{
    private const string WatchesFile = "/proc/sys/fs/inotify/max_user_watches";
    private const int ShareDivisor = 4;
    private const int MinimumDirectories = 16;

    /// <summary>The limit read from <c>/proc</c>, or null off Linux or when it cannot be read.</summary>
    public static int? ReadMaximumWatches()
    {
        if (!OperatingSystem.IsLinux())
        {
            return null;
        }

        try
        {
            if (int.TryParse(File.ReadAllText(WatchesFile).Trim(), out var watches) && watches > 0)
            {
                return watches;
            }

            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// How many directories one tab may watch: a quarter of the watch limit (at least 16), never above
    /// <paramref name="configured"/>; the configured value stands when the limit is unknown.
    /// </summary>
    public static int DirectoryCap(int? watches, int configured) =>
        watches is { } limit ? Math.Min(configured, Math.Max(MinimumDirectories, limit / ShareDivisor)) : configured;
}
