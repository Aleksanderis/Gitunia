using Gitunia.Core.Config;
using Gitunia.Core.Config.Models;
using Xunit;

namespace Gitunia.Core.Tests.Config;

[Trait("Os", "Independent")]
public class StartupOptionsTests
{
    [Theory]
    [InlineData("{}", true, false, 0)]
    [InlineData("""{ "reloadSession": false, "openCurrentDirectory": true }""", false, true, 0)]
    [InlineData("""{ "reloadSession": "no", "openCurrentDirectory": 1 }""", true, false, 2)]
    public void GivenAConfig_WhenReadingTheOptions_ThenTheStartupFlagsFollowIt(
        string text,
        bool reloads,
        bool opensCurrentDirectory,
        int expectedProblems)
    {
        var problems = new List<ConfigProblem>();
        var document = ConfigLoader.Parse(text, problems);

        var options = OptionsConfigurator.Read(document, "/home/someone", _ => true, problems);

        Assert.Equal(reloads, options.ReloadSession);
        Assert.Equal(opensCurrentDirectory, options.OpenCurrentDirectory);
        Assert.Equal(expectedProblems, problems.Count);
    }

    [Theory]
    [InlineData("{}", true, 0)]
    [InlineData("""{ "showUncommittedRow": false }""", false, 0)]
    [InlineData("""{ "showUncommittedRow": "no" }""", true, 1)]
    public void GivenAConfig_WhenReadingTheOptions_ThenTheUncommittedRowFlagFollowsIt(
        string text,
        bool shows,
        int expectedProblems)
    {
        var problems = new List<ConfigProblem>();
        var document = ConfigLoader.Parse(text, problems);

        var options = OptionsConfigurator.Read(document, "/home/someone", _ => true, problems);

        Assert.Equal(shows, options.ShowUncommittedRow);
        Assert.Equal(expectedProblems, problems.Count);
    }
}
