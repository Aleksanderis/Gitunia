using Gitunia.Core.DiffPane;
using Gitunia.Git.Diff.Models;
using Xunit;

namespace Gitunia.Core.Tests.DiffPane;

[Trait("Os", "Independent")]
public sealed class RepoViewOverridesTests
{
    private static readonly DiffViewPrefs Defaults = new(new DiffOptions(5, false, true), Wrap: true);

    [Fact]
    public void GivenNoOverrides_WhenLaidOverDefaults_ThenTheDefaultsShow()
    {
        Assert.True(RepoViewOverrides.None.IsEmpty);
        Assert.Equal(Defaults, RepoViewOverrides.None.Over(Defaults));
    }

    [Fact]
    public void GivenOneOverride_WhenLaidOverDefaults_ThenOnlyThatMemberDiffers()
    {
        var overrides = new RepoViewOverrides(Wrap: false);

        var prefs = overrides.Over(Defaults);

        Assert.False(prefs.Wrap);
        Assert.Equal(Defaults.Options, prefs.Options);
        Assert.Equal(Defaults.Split, prefs.Split);
        Assert.False(overrides.IsEmpty);
    }

    [Fact]
    public void GivenOptions_WhenRemembered_ThenAllThreeGitSideMembersWin()
    {
        var overrides = RepoViewOverrides.None.WithOptions(new DiffOptions(9, true, false));

        var prefs = overrides.Over(Defaults);

        Assert.Equal(new DiffOptions(9, true, false), prefs.Options);
        Assert.True(prefs.Wrap);
    }
}
