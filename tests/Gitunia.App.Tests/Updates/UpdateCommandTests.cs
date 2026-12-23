using System.Net;
using System.Runtime.InteropServices;
using Gitunia.App.Updates;
using Gitunia.Platform.Updates;
using Xunit;

namespace Gitunia.App.Tests.Updates;

[Trait("Os", "Platform")]
public sealed class UpdateCommandTests : IDisposable
{
    private const string OldBinaryText = "old binary";

    private readonly string _directory = Directory.CreateTempSubdirectory("gitunia-update-test-").FullName;
    private readonly FakeReleaseServer _server = new();
    private readonly HttpClient _client;
    private readonly StringWriter _output = new();
    private readonly string _executable;

    public UpdateCommandTests()
    {
        _client = new HttpClient(_server);
        _executable = Path.Combine(_directory, "gitunia");
        File.WriteAllText(_executable, OldBinaryText);
    }

    public void Dispose()
    {
        _client.Dispose();
        _output.Dispose();
        Directory.Delete(_directory, recursive: true);
    }

    [Theory]
    [InlineData("ID=ubuntu\n", "sudo apt remove gitunia")]
    [InlineData("ID=fedora\n", "sudo dnf remove gitunia")]
    public async Task GivenAPackageManagedLinuxInstall_WhenUpdating_ThenTheSwitchToTheSelfUpdatingInstallIsExplained(
        string osRelease,
        string removeCommand)
    {
        FakeRelease.ServeLinux(_server, "1.3.0");
        var facts = new InstallFacts("/usr/bin/gitunia", null, HostSystem.Linux, osRelease);

        await RunAsync("1.2.3", facts, checkOnly: false);

        var text = _output.ToString();
        Assert.Contains("GITUNIA_METHOD=package sh", text);
        Assert.Contains(removeCommand, text);
        Assert.Contains("remove the package and run the script:", text);
        var lines = text.Split('\n').Select(line => line.Trim());
        Assert.Contains(UpdateAdvice.InstallScriptCommand, lines);
    }

    [Fact]
    public async Task GivenAPackageCopyAndAScriptCopy_WhenUpdating_ThenTheOtherCopyIsNamedBeforeTheAdvice()
    {
        FakeRelease.ServeLinux(_server, "1.3.0");
        var facts = new InstallFacts("/usr/bin/gitunia", null, HostSystem.Linux, "ID=arch\n", "/home/me/.local/bin/gitunia");

        await RunAsync("1.2.3", facts, checkOnly: false);

        var text = _output.ToString();
        Assert.StartsWith("Gitunia 1.3.0 is available", text);
        var other = text.IndexOf("/home/me/.local/bin/gitunia", StringComparison.Ordinal);
        Assert.True(other > 0);
        Assert.True(other < text.IndexOf("yay -Syu", StringComparison.Ordinal));
        Assert.Contains("this one (/usr/bin/gitunia) runs instead", text);
        Assert.Contains("sudo pacman -R gitunia", text);
        Assert.Contains("hash -r", text);
        Assert.DoesNotContain("remove the package and run the script:", text);
    }

    [Theory]
    [InlineData("ID=ubuntu\n", "sudo apt remove gitunia")]
    [InlineData("ID=fedora\n", "sudo dnf remove gitunia")]
    public async Task GivenAnAptOrDnfCopyAndAScriptCopy_WhenUpdating_ThenTheOtherCopyAndRemoveCommandAreShown(
        string osRelease,
        string removeCommand)
    {
        FakeRelease.ServeLinux(_server, "1.3.0");
        var facts = new InstallFacts("/usr/bin/gitunia", null, HostSystem.Linux, osRelease, "/home/me/.local/bin/gitunia");

        await RunAsync("1.2.3", facts, checkOnly: false);

        Assert.Contains("/home/me/.local/bin/gitunia", _output.ToString());
        Assert.Contains(removeCommand, _output.ToString());
    }

    [Fact]
    public async Task GivenAPackageCopyAndNoScriptCopy_WhenUpdating_ThenNothingAboutAnotherCopyIsPrinted()
    {
        FakeRelease.ServeLinux(_server, "1.3.0");
        var facts = new InstallFacts("/usr/bin/gitunia", null, HostSystem.Linux, "ID=ubuntu\n");

        await RunAsync("1.2.3", facts, checkOnly: false);

        Assert.DoesNotContain("hash -r", _output.ToString());
        Assert.Contains("remove the package and run the script:", _output.ToString());
    }

    [Theory]
    [InlineData(PacmanPackage.AurBinary)]
    [InlineData(PacmanPackage.AurSource)]
    [InlineData(PacmanPackage.Unknown)]
    public async Task GivenAPacmanCopy_WhenUpdating_ThenTheAurHelperIsNamedAndNotOurScript(PacmanPackage package)
    {
        FakeRelease.ServeLinux(_server, "1.3.0");

        var exitCode = await RunAsync("1.2.3", PacmanFacts(package), checkOnly: false);

        var text = _output.ToString();
        Assert.Equal(UpdateExitCode.Success, exitCode);
        Assert.Contains("AUR helper, or the way you installed it", text);
        Assert.Contains("yay -Syu", text);
        Assert.DoesNotContain("install.sh", text);
    }

    [Fact]
    public async Task GivenACopyFromOurOldArchPackage_WhenUpdating_ThenTheSwitchToTheAurIsShown()
    {
        FakeRelease.ServeLinux(_server, "1.3.0");

        await RunAsync("1.2.3", PacmanFacts(PacmanPackage.OldRelease), checkOnly: false);

        var lines = _output.ToString().Split('\n').Select(line => line.Trim()).ToList();
        Assert.Contains("sudo pacman -R gitunia", lines);
        Assert.Contains("yay -S gitunia-bin", lines);
        Assert.DoesNotContain("install.sh", _output.ToString());
    }

    [Fact]
    public async Task GivenAnAurBinaryCopyAndAScriptCopy_WhenUpdating_ThenTheRemovalNamesGituniaBin()
    {
        FakeRelease.ServeLinux(_server, "1.3.0");
        var facts = PacmanFacts(PacmanPackage.AurBinary) with { OtherScriptCopyPath = "/home/me/.local/bin/gitunia" };

        await RunAsync("1.2.3", facts, checkOnly: false);

        Assert.Contains("sudo pacman -R gitunia-bin", _output.ToString());
    }

    [Theory]
    [InlineData(false, UpdateExitCode.Success)]
    [InlineData(true, UpdateExitCode.Failed)]
    public async Task GivenAPacmanCopyBuiltWithoutAVersion_WhenUpdating_ThenTheAurAdviceIsShownWithoutAskingTheServer(
        bool checkOnly,
        int expected)
    {
        var exitCode = await RunAsync("0.0.0-dev", PacmanFacts(PacmanPackage.AurSource), checkOnly);

        Assert.Equal(expected, exitCode);
        Assert.Equal(checkOnly, _output.ToString().Contains("no release version to compare", StringComparison.Ordinal));
        Assert.Contains("yay -Syu", _output.ToString());
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task GivenTheLatestReleaseIsInstalled_WhenUpdating_ThenItReportsUpToDateAndDownloadsNothing()
    {
        FakeRelease.ServeLinux(_server, "1.2.3");

        var exitCode = await RunAsync("1.2.3", ScriptFacts(), checkOnly: false);

        Assert.Equal(UpdateExitCode.Success, exitCode);
        Assert.Contains("1.2.3 is up to date", _output.ToString());
        Assert.Equal(0, _server.CountRequestsEndingWith(".tar.gz"));
        Assert.Equal(OldBinaryText, File.ReadAllText(_executable));
    }

    [Fact]
    public async Task GivenANewerRelease_WhenCheckingOnly_ThenTheExitCodeSaysSoAndNothingChanges()
    {
        FakeRelease.ServeLinux(_server, "1.3.0");

        var exitCode = await RunAsync("1.2.3", ScriptFacts(), checkOnly: true);

        Assert.Equal(UpdateExitCode.UpdateAvailable, exitCode);
        Assert.Contains("1.3.0 is available (you have 1.2.3)", _output.ToString());
        Assert.Equal(0, _server.CountRequestsEndingWith(".tar.gz"));
        Assert.Equal(OldBinaryText, File.ReadAllText(_executable));
    }

    [Fact]
    public async Task GivenAnOlderRelease_WhenCheckingOnly_ThenItIsNotAnUpdate()
    {
        FakeRelease.ServeLinux(_server, "1.0.0");

        var exitCode = await RunAsync("1.2.3", ScriptFacts(), checkOnly: true);

        Assert.Equal(UpdateExitCode.Success, exitCode);
    }

    [Fact]
    public async Task GivenAScriptInstallAndANewerRelease_WhenUpdating_ThenTheBinaryIsReplacedByTheVerifiedOne()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The fake release binary is a shell script.");
        FakeRelease.ServeLinux(_server, "1.3.0");

        var exitCode = await RunAsync("1.2.3", ScriptFacts(), checkOnly: false);

        Assert.Equal(UpdateExitCode.Success, exitCode);
        Assert.Contains("Updated Gitunia 1.2.3 -> 1.3.0", _output.ToString());
        Assert.Contains("echo \"gitunia 1.3.0\"", File.ReadAllText(_executable));
        Assert.Equal(["gitunia"], Directory.GetFiles(_directory).Select(Path.GetFileName));
    }

    [Fact]
    public async Task GivenAWrongChecksum_WhenUpdating_ThenTheBinaryIsUntouchedAndTheManualStepsAreShown()
    {
        var archiveName = FakeRelease.ServeLinux(_server, "1.3.0");
        _server.Serve($"{FakeRelease.BaseUrl}{archiveName}.sha256", $"{new string('0', 64)}  {archiveName}\n");

        var exitCode = await RunAsync("1.2.3", ScriptFacts(), checkOnly: false);

        Assert.Equal(UpdateExitCode.Failed, exitCode);
        Assert.Contains("checksum mismatch", _output.ToString());
        Assert.Contains($"{FakeRelease.BaseUrl}{archiveName}", _output.ToString());
        Assert.Equal(OldBinaryText, File.ReadAllText(_executable));
    }

    [Fact]
    public async Task GivenADownloadThatEndsEarly_WhenUpdating_ThenTheBinaryIsUntouched()
    {
        var archiveName = FakeRelease.ServeLinux(_server, "1.3.0");
        var archive = FakeRelease.TarGz("gitunia", FakeRelease.Script("1.3.0"));
        _server.Serve($"{FakeRelease.BaseUrl}{archiveName}", archive[..(archive.Length / 2)], archive.Length);

        var exitCode = await RunAsync("1.2.3", ScriptFacts(), checkOnly: false);

        Assert.Equal(UpdateExitCode.Failed, exitCode);
        Assert.Contains("download failed", _output.ToString());
        Assert.Equal(OldBinaryText, File.ReadAllText(_executable));
    }

    [Fact]
    public async Task GivenAnArchiveWithoutTheBinary_WhenUpdating_ThenTheBinaryIsUntouched()
    {
        var archiveName = "gitunia-1.3.0-linux-x64.tar.gz";
        var archive = FakeRelease.TarGz("gitunia-1.3.0-linux-x64/README.md", [1, 2, 3]);
        _server.Serve($"{FakeRelease.BaseUrl}{archiveName}", archive);
        _server.Serve($"{FakeRelease.BaseUrl}{archiveName}.sha256", $"{FakeRelease.Sha256(archive)}  {archiveName}");
        _server.Serve(FakeRelease.LatestUrl, FakeRelease.Json("1.3.0", [archiveName, $"{archiveName}.sha256"]));

        var exitCode = await RunAsync("1.2.3", ScriptFacts(), checkOnly: false);

        Assert.Equal(UpdateExitCode.Failed, exitCode);
        Assert.Contains("holds no gitunia", _output.ToString());
        Assert.Equal(OldBinaryText, File.ReadAllText(_executable));
    }

    [Fact]
    public async Task GivenANewBinaryThatReportsAnotherVersion_WhenUpdating_ThenTheBinaryIsUntouched()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The fake release binary is a shell script.");
        FakeRelease.ServeLinux(_server, "1.3.0", reportedVersion: "9.9.9");

        var exitCode = await RunAsync("1.2.3", ScriptFacts(), checkOnly: false);

        Assert.Equal(UpdateExitCode.Failed, exitCode);
        Assert.Contains("did not report version 1.3.0 (9.9.9)", _output.ToString());
        Assert.Equal(OldBinaryText, File.ReadAllText(_executable));
    }

    [Fact]
    public async Task GivenANewBinaryThatCannotRun_WhenUpdating_ThenTheBinaryIsUntouched()
    {
        var archiveName = "gitunia-1.3.0-linux-x64.tar.gz";
        var archive = FakeRelease.TarGz("gitunia", [0, 1, 2, 3]);
        _server.Serve($"{FakeRelease.BaseUrl}{archiveName}", archive);
        _server.Serve($"{FakeRelease.BaseUrl}{archiveName}.sha256", $"{FakeRelease.Sha256(archive)}  {archiveName}");
        _server.Serve(FakeRelease.LatestUrl, FakeRelease.Json("1.3.0", [archiveName, $"{archiveName}.sha256"]));

        var exitCode = await RunAsync("1.2.3", ScriptFacts(), checkOnly: false);

        Assert.Equal(UpdateExitCode.Failed, exitCode);
        Assert.Contains("it did not run", _output.ToString());
        Assert.Equal(OldBinaryText, File.ReadAllText(_executable));
    }

    [Fact]
    public async Task GivenAReleaseWithoutAChecksumFile_WhenUpdating_ThenNothingIsInstalled()
    {
        var archiveName = FakeRelease.ServeLinux(_server, "1.3.0");
        _server.Serve(FakeRelease.LatestUrl, FakeRelease.Json("1.3.0", [archiveName]));

        var exitCode = await RunAsync("1.2.3", ScriptFacts(), checkOnly: false);

        Assert.Equal(UpdateExitCode.Failed, exitCode);
        Assert.Contains("no checksum file", _output.ToString());
        Assert.Equal(OldBinaryText, File.ReadAllText(_executable));
    }

    [Fact]
    public async Task GivenAReleaseWithoutAnArchiveForThisSystem_WhenUpdating_ThenItSaysSo()
    {
        FakeRelease.ServeLinux(_server, "1.3.0");

        var exitCode = await RunAsync("1.2.3", ScriptFacts(), checkOnly: false, Architecture.Arm64);

        Assert.Equal(UpdateExitCode.Failed, exitCode);
        Assert.Contains("has no archive for this system", _output.ToString());
    }

    [Theory]
    [InlineData(HostSystem.MacOs, "/opt/homebrew/bin/gitunia", "brew upgrade gitunia")]
    [InlineData(HostSystem.Windows, "C:\\Users\\me\\AppData\\Local\\Microsoft\\WinGet\\Packages\\g\\gitunia.exe", "winget upgrade Gitunia.Gitunia")]
    [InlineData(HostSystem.Linux, "/usr/bin/gitunia", "install.sh")]
    public async Task GivenAPackageManagedInstall_WhenUpdating_ThenTheCommandIsShownAndNothingIsDownloaded(
        HostSystem system,
        string path,
        string expectedCommandPart)
    {
        FakeRelease.ServeLinux(_server, "1.3.0");
        var facts = new InstallFacts(path, null, system, "ID=ubuntu\n");

        var exitCode = await RunAsync("1.2.3", facts, checkOnly: false);

        Assert.Equal(UpdateExitCode.Success, exitCode);
        Assert.Contains(expectedCommandPart, _output.ToString());
        Assert.Equal(0, _server.CountRequestsEndingWith(".tar.gz"));
        Assert.Equal(OldBinaryText, File.ReadAllText(_executable));
    }

    [Fact]
    public async Task GivenAnUnrecognisedInstall_WhenUpdating_ThenTheArchiveAddressIsShownAndNothingIsReplaced()
    {
        var archiveName = FakeRelease.ServeLinux(_server, "1.3.0");
        var facts = new InstallFacts(_executable, null, HostSystem.Linux, null);

        var exitCode = await RunAsync("1.2.3", facts, checkOnly: false);

        Assert.Equal(UpdateExitCode.Success, exitCode);
        Assert.Contains($"{FakeRelease.BaseUrl}{archiveName}", _output.ToString());
        Assert.Equal(0, _server.CountRequestsEndingWith(".tar.gz"));
        Assert.Equal(OldBinaryText, File.ReadAllText(_executable));
    }

    [Fact]
    public async Task GivenADevelopmentBuild_WhenUpdating_ThenItRefusesWithoutAskingTheServer()
    {
        FakeRelease.ServeLinux(_server, "1.3.0");

        var exitCode = await RunAsync("0.0.0-dev", ScriptFacts(), checkOnly: false);

        Assert.Equal(UpdateExitCode.Failed, exitCode);
        Assert.Contains("development build", _output.ToString());
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task GivenTheServerFails_WhenUpdating_ThenTheReasonAndTheReleasesPageAreShown()
    {
        _server.Fail(FakeRelease.LatestUrl, HttpStatusCode.Forbidden);

        var exitCode = await RunAsync("1.2.3", ScriptFacts(), checkOnly: false);

        Assert.Equal(UpdateExitCode.Failed, exitCode);
        Assert.Contains("could not read the latest release", _output.ToString());
        Assert.Contains(UpdateAdvice.ReleasesUrl, _output.ToString());
    }

    [Fact]
    public async Task GivenAnUpdateRun_WhenRequestsAreSent_ThenTheyAddNoAuthorizationOrCookieHeader()
    {
        FakeRelease.ServeLinux(_server, "1.3.0");

        await RunAsync("1.2.3", ScriptFacts(), checkOnly: true);

        var request = Assert.Single(_server.Requests);
        Assert.Null(request.Headers.Authorization);
        Assert.DoesNotContain(request.Headers, header => header.Key is "Cookie" or "Authorization");
    }

    private static InstallFacts PacmanFacts(PacmanPackage package) =>
        new("/usr/bin/gitunia", null, HostSystem.Linux, "ID=arch\n", PacmanPackage: package);

    private InstallFacts ScriptFacts() => new(_executable, InstallMarker.ScriptValue, HostSystem.Linux, null);

    private async Task<int> RunAsync(
        string version,
        InstallFacts facts,
        bool checkOnly,
        Architecture architecture = Architecture.X64)
    {
        var releaseClient = new ReleaseClient(_client, new Uri(FakeRelease.LatestUrl));
        var command = new UpdateCommand(releaseClient, new ExecutableSwapper(renamesAside: false), _output);

        return await command.RunAsync(new UpdateRequest(version, facts, architecture, checkOnly), CancellationToken.None);
    }
}
