using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Gitunia.Platform.Clipboard;

/// <summary>
/// Reads with <c>wl-paste</c> (Wayland), else <c>xclip</c> or <c>xsel</c> (X11) on Linux, <c>pbpaste</c> on macOS and
/// PowerShell's <c>Get-Clipboard</c> on Windows. Null when no tool can read it: a paste then takes the last copy made
/// in Gitunia.
/// </summary>
/// <param name="getEnvironmentVariable">Looks up the display variables and <c>PATH</c>; null uses the process environment.</param>
public sealed class SystemClipboard(Func<string, string?>? getEnvironmentVariable = null) : ISystemClipboard
{
    // PowerShell takes about a second to start, so its read gets longer than the others.
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan WindowsTimeout = TimeSpan.FromSeconds(5);

    private static readonly string[] PowerShellArguments =
    [
        "-NoProfile",
        "-NonInteractive",
        "-Command",
        "[Console]::OutputEncoding=[Text.Encoding]::UTF8; [Console]::Out.Write((Get-Clipboard -Raw))",
    ];

    private static readonly ClipboardTool[] LinuxTools =
    [
        new("wl-paste", ["--no-newline", "--type", "text"], "WAYLAND_DISPLAY"),
        new("xclip", ["-selection", "clipboard", "-out"], "DISPLAY"),
        new("xsel", ["--clipboard", "--output"], "DISPLAY"),
    ];

    private static readonly ClipboardTool[] MacTools = [new("pbpaste", [])];

    private static readonly ClipboardTool[] WindowsTools =
    [
        new("powershell.exe", PowerShellArguments),
        new("pwsh.exe", PowerShellArguments),
    ];

    private const string PathVariable = "PATH";

    private const char ByteOrderMark = '\uFEFF';

    private readonly Func<string, string?> _getEnvironmentVariable =
        getEnvironmentVariable ?? Environment.GetEnvironmentVariable;

    /// <summary>The programs that read the clipboard on an operating system, the first to try first.</summary>
    /// <param name="platform">The operating system.</param>
    public static IReadOnlyList<ClipboardTool> ToolsFor(OSPlatform platform)
    {
        if (platform == OSPlatform.Windows)
        {
            return WindowsTools;
        }

        if (platform == OSPlatform.OSX)
        {
            return MacTools;
        }

        return platform == OSPlatform.Linux ? LinuxTools : [];
    }

    public async Task<string?> ReadAsync(CancellationToken cancellationToken)
    {
        foreach (var tool in ToolsFor(Current()))
        {
            if (tool.DisplayVariable is { } variable && string.IsNullOrEmpty(_getEnvironmentVariable(variable)))
            {
                continue;
            }

            if (Locate(tool.Program, _getEnvironmentVariable(PathVariable)) is not { } program)
            {
                continue;
            }

            if (await RunAsync(program, tool.Arguments, cancellationToken).ConfigureAwait(false) is { Length: > 0 } text)
            {
                return text;
            }
        }

        return null;
    }

    /// <summary>
    /// The absolute path of a program, or null. Only fully qualified <c>PATH</c> entries count: a bare name would also
    /// be looked up in the current directory, which may be an untrusted repository.
    /// </summary>
    /// <param name="program">The file name, with its extension on Windows.</param>
    /// <param name="path">The <c>PATH</c> value.</param>
    public static string? Locate(string program, string? path)
    {
        const StringSplitOptions splitting = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;
        foreach (var entry in (path ?? string.Empty).Split(Path.PathSeparator, splitting))
        {
            var directory = entry.Trim('"');
            if (!Path.IsPathFullyQualified(directory))
            {
                continue;
            }

            var candidate = Path.Combine(directory, program);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static async Task<string?> RunAsync(
        string program,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(OperatingSystem.IsWindows() ? WindowsTimeout : Timeout);
        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return null;
            }

            // Nothing to type: a tool that asks a question fails instead of waiting.
            process.StandardInput.Close();
            try
            {
                var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
                var errors = process.StandardError.ReadToEndAsync(timeout.Token);
                await Task.WhenAll(output, errors).ConfigureAwait(false);
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);

                if (process.ExitCode != 0)
                {
                    return null;
                }

                var text = await output.ConfigureAwait(false);

                return OperatingSystem.IsWindows() ? text.TrimStart(ByteOrderMark).ReplaceLineEndings("\n") : text;
            }
            catch (OperationCanceledException)
            {
                process.Kill();

                return null;
            }
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
        {
            return null;
        }
    }

    private static OSPlatform Current()
    {
        if (OperatingSystem.IsWindows())
        {
            return OSPlatform.Windows;
        }

        return OperatingSystem.IsMacOS() ? OSPlatform.OSX : OSPlatform.Linux;
    }
}
