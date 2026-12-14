using System.Text.Json;
using Gitunia.Core.Config;
using Gitunia.Core.Config.Models;
using Gitunia.Core.DiffPane;
using Gitunia.Git.Diff.Models;
using Xunit;

namespace Gitunia.Core.Tests.Config;

[Trait("Os", "Independent")]
public sealed class DiffOptionsConfiguratorTests
{
    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement;

    [Fact]
    public void GivenAFullDiffObject_WhenParsing_ThenEveryDefaultIsRead()
    {
        var problems = new List<ConfigProblem>();

        var prefs = OptionsConfigurator.ParseDiff(
            Json("""{ "wrap": true, "split": true, "ignoreWhitespace": true, "showWhitespace": true, "context": 7 }"""),
            problems);

        Assert.Equal(new DiffViewPrefs(new DiffOptions(7, false, true), true, true, true), prefs);
        Assert.Empty(problems);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "wrap": null, "other": 3 }""")]
    public void GivenNoUsableMember_WhenParsing_ThenTheDefaultsApplyWithoutProblems(string json)
    {
        var problems = new List<ConfigProblem>();

        var prefs = OptionsConfigurator.ParseDiff(Json(json), problems);

        Assert.Equal(DiffViewPrefs.Default, prefs);
        Assert.Empty(problems);
    }

    [Theory]
    [InlineData("""{ "wrap": "yes" }""", "diff.wrap")]
    [InlineData("""{ "split": 1 }""", "diff.split")]
    [InlineData("""{ "context": -1 }""", "diff.context")]
    [InlineData("""{ "context": 1000 }""", "diff.context")]
    [InlineData("""{ "context": 2.5 }""", "diff.context")]
    [InlineData("""{ "context": "3" }""", "diff.context")]
    public void GivenABadMember_WhenParsing_ThenItIsReportedAndKeepsItsDefault(string json, string path)
    {
        var problems = new List<ConfigProblem>();

        var prefs = OptionsConfigurator.ParseDiff(Json(json), problems);

        Assert.Equal(DiffViewPrefs.Default, prefs);
        Assert.Equal(path, Assert.Single(problems).Path);
    }

    [Fact]
    public void GivenADiffThatIsNoObject_WhenParsing_ThenItIsReportedAndTheDefaultsApply()
    {
        var problems = new List<ConfigProblem>();

        var prefs = OptionsConfigurator.ParseDiff(Json("5"), problems);

        Assert.Equal(DiffViewPrefs.Default, prefs);
        Assert.Equal("diff", Assert.Single(problems).Path);
    }

    [Fact]
    public void GivenADiffObjectInTheFile_WhenReadingTheOptions_ThenTheOptionsCarryTheDiffDefaults()
    {
        var document = JsonSerializer.Deserialize(
            """{ "diff": { "wrap": true } }""",
            ConfigJsonContext.Default.ConfigDocument)!;

        var options = OptionsConfigurator.Read(document, "home", _ => true, []);

        Assert.True(options.DiffView.Wrap);
        Assert.False(options.DiffView.Split);
    }
}
