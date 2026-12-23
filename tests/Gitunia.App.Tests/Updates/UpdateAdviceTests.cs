using Gitunia.App.Updates;
using Gitunia.Platform.Updates;
using Xunit;

namespace Gitunia.App.Tests.Updates;

[Trait("Os", "Independent")]
public class UpdateAdviceTests
{
    [Theory]
    [InlineData(InstallRoute.Homebrew, "brew upgrade gitunia")]
    [InlineData(InstallRoute.Winget, "winget upgrade Gitunia.Gitunia")]
    [InlineData(InstallRoute.Script, "gitunia update")]
    [InlineData(InstallRoute.Pacman, "gitunia update")]
    [InlineData(InstallRoute.Apt, "gitunia update")]
    [InlineData(InstallRoute.Unknown, "gitunia update")]
    public void GivenAnInstallRoute_WhenAskingForTheHintCommand_ThenOnlyHomebrewAndWingetNameTheirOwn(
        InstallRoute route,
        string expected)
    {
        Assert.Equal(expected, UpdateAdvice.HintCommandFor(route));
    }

    [Theory]
    [InlineData(InstallRoute.Apt)]
    [InlineData(InstallRoute.Dnf)]
    public void GivenALinuxPackageRoute_WhenAskingForTheUpdateCommand_ThenTheScriptIsAskedForThePackage(InstallRoute route)
    {
        Assert.EndsWith("GITUNIA_METHOD=package sh", UpdateAdvice.CommandFor(route));
    }

    [Fact]
    public void GivenAPacmanRoute_WhenAskingForTheUpdateCommand_ThenTheAurHelperIsNamed()
    {
        Assert.Equal("yay -Syu", UpdateAdvice.CommandFor(InstallRoute.Pacman));
    }

    [Theory]
    [InlineData(PacmanPackage.AurBinary, "sudo pacman -R gitunia-bin")]
    [InlineData(PacmanPackage.AurSource, "sudo pacman -R gitunia")]
    [InlineData(PacmanPackage.OldRelease, "sudo pacman -R gitunia")]
    [InlineData(PacmanPackage.Unknown, "sudo pacman -R gitunia")]
    public void GivenAPacmanPackage_WhenAskingForTheRemoveCommand_ThenItNamesThatPackage(PacmanPackage package, string expected)
    {
        Assert.Equal(expected, UpdateAdvice.RemovePackageCommandFor(InstallRoute.Pacman, package));
    }
}
