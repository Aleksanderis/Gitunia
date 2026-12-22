using System.ComponentModel;
using System.Diagnostics;

namespace Gitunia.Platform.Clipboard;

/// <summary>
/// Linux reads with <c>wl-paste</c> (Wayland), else <c>xclip</c> or <c>xsel</c> (X11). Windows and macOS are not
/// supported yet: the read gives null and a paste takes the last copy made in Gitunia.
/// </summary>
/// <param name="getEnvironmentVariable">Looks up the display variables; null uses the process environment.</param>
public sealed class SystemClipboard(Func<string, string?>? getEnvironmentVariable = null) : ISystemClipboard
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

    private static readonly ClipboardTool[] LinuxTools =
    [
        new("wl-paste", ["--no-newline"], "WAYLAND_DISPLAY"),
        new("xclip", ["-selection", "clipboard", "-out"], "DISPLAY"),
        new("xsel", ["--clipboard", "--output"], "DISPLAY"),
    ];

    private readonly Func<string, string?> _getEnvironmentVariable =
        getEnvironmentVariable ?? Environment.GetEnvironmentVariable;

    public async Task<string?> ReadAsync(CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsLinux())
        {
            return null;
        }

        foreach (var tool in LinuxTools)
        {
            if (string.IsNullOrEmpty(_getEnvironmentVariable(tool.DisplayVariable)))
            {
                continue;
            }

            if (await RunAsync(tool, cancellationToken).ConfigureAwait(false) is { Length: > 0 } text)
            {
                return text;
            }
        }

        return null;
    }

    private static async Task<string?> RunAsync(ClipboardTool tool, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo(tool.Program)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in tool.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Timeout);
        try
        {
            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return null;
            }

            try
            {
                var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
                var errors = process.StandardError.ReadToEndAsync(timeout.Token);
                await Task.WhenAll(output, errors).ConfigureAwait(false);
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);

                return process.ExitCode == 0 ? await output.ConfigureAwait(false) : null;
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
}
