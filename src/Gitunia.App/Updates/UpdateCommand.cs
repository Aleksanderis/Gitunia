using System.Runtime.InteropServices;
using Gitunia.Core.Updates;
using Gitunia.Platform.Updates;

namespace Gitunia.App.Updates;

/// <summary>
/// <c>gitunia update [--check]</c>: compares the running version with the latest release and, for an install a script made,
/// replaces the binary after checking the download's checksum and running the new binary with <c>--version</c>. A package
/// manager's install gets its command printed instead; nothing it owns is touched. Writes to the given writer only.
/// </summary>
public sealed class UpdateCommand(ReleaseClient client, ExecutableSwapper swapper, TextWriter output)
{
    private const string ChecksumSuffix = ".sha256";
    private const string WorkFolderPrefix = "gitunia-update-";
    private const string BinaryFileName = "new-binary";

    /// <summary>Runs the command and returns its exit code (<see cref="UpdateExitCode"/>). Never throws but for cancellation.</summary>
    public async Task<int> RunAsync(UpdateRequest request, CancellationToken cancellationToken)
    {
        var route = request.Facts is null ? InstallRoute.Unknown : InstallRouteDetector.Detect(request.Facts);
        if (!ReleaseVersion.TryParse(request.CurrentVersion, out var current) || current.IsDevelopmentBuild)
        {
            // A pacman-owned build without a release version: built from a clone, from an archive of an untagged commit,
            // or from the source archive of v0.28.1 or older (a newer tag's archive carries its version). pacman updates
            // it too.
            if (route == InstallRoute.Pacman)
            {
                if (request.CheckOnly)
                {
                    await output.WriteLineAsync($"gitunia update: this build ({request.CurrentVersion}) has no release version to compare.");
                }

                await ExplainPacmanUpdateAsync(request.Facts);

                // A check that compared nothing is a failed check.
                return request.CheckOnly ? UpdateExitCode.Failed : UpdateExitCode.Success;
            }

            await output.WriteLineAsync($"gitunia update: this is a development build ({request.CurrentVersion}), not a release.");

            return UpdateExitCode.Failed;
        }

        ReleaseInfo latest;
        try
        {
            latest = await client.GetLatestAsync(cancellationToken);
        }
        catch (UpdateException exception)
        {
            await output.WriteLineAsync($"gitunia update: {exception.Message}");
            await output.WriteLineAsync($"Releases: {UpdateAdvice.ReleasesUrl}");

            return UpdateExitCode.Failed;
        }

        if (!latest.Version.IsNewerThan(current))
        {
            await output.WriteLineAsync($"Gitunia {current} is up to date.");

            return UpdateExitCode.Success;
        }

        await output.WriteLineAsync($"Gitunia {latest.Version} is available (you have {current}).");
        if (request.CheckOnly)
        {
            return UpdateExitCode.UpdateAvailable;
        }

        if (route != InstallRoute.Script || request.Facts is null)
        {
            await ExplainManualUpdateAsync(route, request, latest);

            return UpdateExitCode.Success;
        }

        return await ReplaceAsync(request.Facts, request.Architecture, current, latest, cancellationToken);
    }

    private async Task ExplainManualUpdateAsync(InstallRoute route, UpdateRequest request, ReleaseInfo latest)
    {
        if (route == InstallRoute.Pacman)
        {
            await ExplainPacmanUpdateAsync(request.Facts);

            return;
        }

        var command = UpdateAdvice.CommandFor(route);
        if (command is not null)
        {
            await WriteOtherCopyAdviceAsync(route, request.Facts);
            await output.WriteLineAsync($"This copy is managed by your package manager ({route}); update it with:");
            await output.WriteLineAsync($"  {command}");
            await WriteSwitchAdviceAsync(route, request.Facts);

            return;
        }

        await output.WriteLineAsync("This copy was not installed by an install script or a package manager, so it is not replaced.");
        var system = request.Facts?.System ?? InstallFactsReader.CurrentSystem();
        var suffix = ReleaseTarget.ArchiveSuffix(system, request.Architecture);
        var asset = suffix is null ? null : latest.FindBySuffix(suffix);
        var download = asset is null ? UpdateAdvice.ReleasesUrl : asset.Url.ToString();
        await output.WriteLineAsync($"Download it, unpack it and replace gitunia yourself: {download}");
    }

    // Pacman copies come from the AUR (or from our old Arch package), so our install script is not named as a way to update.
    private async Task ExplainPacmanUpdateAsync(InstallFacts? facts)
    {
        await WriteOtherCopyAdviceAsync(InstallRoute.Pacman, facts);
        if (facts?.PacmanPackage == PacmanPackage.OldRelease)
        {
            await output.WriteLineAsync("This copy is our old Arch package, which is no longer published. Switch to the community AUR package:");
            await output.WriteLineAsync($"  {UpdateAdvice.RemovePackageCommandFor(InstallRoute.Pacman, facts.PacmanPackage)}");
            await output.WriteLineAsync($"  {UpdateAdvice.AurInstallCommand}");

            return;
        }

        await output.WriteLineAsync("This copy was installed with pacman. Update it with your AUR helper, or the way you installed it, for example:");
        await output.WriteLineAsync($"  {UpdateAdvice.PacmanUpdateCommand}");
    }

    // The self-updating copy exists but the shell started this one: say so first, then how to make the shell pick the other.
    private async Task WriteOtherCopyAdviceAsync(InstallRoute route, InstallFacts? facts)
    {
        var remove = facts is null ? null : UpdateAdvice.RemovePackageCommandFor(route, facts.PacmanPackage);
        if (remove is null || facts?.OtherScriptCopyPath is not { } other)
        {
            return;
        }

        await output.WriteLineAsync($"Another copy of Gitunia that updates itself exists at {other}, but this one ({facts.ExecutablePath}) runs instead.");
        await output.WriteLineAsync("To use the self-updating copy: remove this package, then run `hash -r` (or open a new terminal):");
        await output.WriteLineAsync($"  {remove}");
    }

    private async Task WriteSwitchAdviceAsync(InstallRoute route, InstallFacts? facts)
    {
        var remove = UpdateAdvice.RemovePackageCommandFor(route);
        if (remove is null || facts?.OtherScriptCopyPath is not null)
        {
            return;
        }

        await output.WriteLineAsync("To switch to an install that `gitunia update` replaces itself, remove the package and run the script:");
        await output.WriteLineAsync($"  {remove}");
        await output.WriteLineAsync($"  {UpdateAdvice.InstallScriptCommand}");
    }

    private async Task<int> ReplaceAsync(
        InstallFacts facts,
        Architecture architecture,
        ReleaseVersion current,
        ReleaseInfo latest,
        CancellationToken cancellationToken)
    {
        var suffix = ReleaseTarget.ArchiveSuffix(facts.System, architecture);
        var asset = suffix is null ? null : latest.FindBySuffix(suffix);
        if (asset is null)
        {
            await output.WriteLineAsync($"gitunia update: release {latest.Version} has no archive for this system.");
            await output.WriteLineAsync($"Releases: {UpdateAdvice.ReleasesUrl}");

            return UpdateExitCode.Failed;
        }

        await output.WriteLineAsync($"Updating {facts.ExecutablePath} from {asset.Url}");
        var work = Path.Combine(Path.GetTempPath(), $"{WorkFolderPrefix}{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(work);
            await DownloadAndSwapAsync(facts, asset, latest, work, cancellationToken);
        }
        catch (Exception exception) when (exception is UpdateException or IOException or UnauthorizedAccessException)
        {
            await output.WriteLineAsync($"gitunia update: {exception.Message}");
            if (exception is UnauthorizedAccessException)
            {
                var folder = Path.GetDirectoryName(facts.ExecutablePath);
                await output.WriteLineAsync(
                    $"Gitunia cannot write to {folder}: run the update with the rights that folder needs, or use the install script.");
            }

            await output.WriteLineAsync($"The installed binary was left as it was. Do it by hand: download {asset.Url}, unpack it and replace {facts.ExecutablePath}.");

            return UpdateExitCode.Failed;
        }
        finally
        {
            DeleteWorkFolder(work);
        }

        await output.WriteLineAsync($"Updated Gitunia {current} -> {latest.Version}.");

        return UpdateExitCode.Success;
    }

    private async Task DownloadAndSwapAsync(
        InstallFacts facts,
        ReleaseAsset asset,
        ReleaseInfo latest,
        string work,
        CancellationToken cancellationToken)
    {
        var expected = latest.Version;
        var checksum = FindChecksum(asset, latest);
        var archivePath = Path.Combine(work, asset.Name);
        await client.DownloadFileAsync(asset.Url, archivePath, cancellationToken);
        var checksumText = await client.DownloadTextAsync(checksum, cancellationToken);
        ReleaseArchive.VerifyChecksum(archivePath, checksumText);

        var newBinary = Path.Combine(work, BinaryFileName + Path.GetExtension(facts.ExecutablePath));
        ReleaseArchive.ExtractBinary(archivePath, ReleaseTarget.BinaryName(facts.System), newBinary);
        var reported = await BinaryProbe.ReadVersionAsync(newBinary, cancellationToken);
        if (reported is null || reported.CompareTo(expected) != 0)
        {
            throw new UpdateException(
                $"the downloaded binary did not report version {expected} ({reported?.ToString() ?? "it did not run"})");
        }

        swapper.Replace(facts.ExecutablePath, newBinary);
    }

    // The release lists the checksum as its own asset (the archive's name plus .sha256).
    private static Uri FindChecksum(ReleaseAsset asset, ReleaseInfo latest)
    {
        var checksum = latest.FindByName($"{asset.Name}{ChecksumSuffix}");
        if (checksum is null)
        {
            throw new UpdateException($"the release has no checksum file for {asset.Name}");
        }

        return checksum.Url;
    }

    private static void DeleteWorkFolder(string work)
    {
        try
        {
            Directory.Delete(work, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A leftover temporary folder is harmless; the operating system clears it.
        }
    }
}
