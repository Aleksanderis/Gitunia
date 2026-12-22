using Gitunia.Git.Watching;
using Xunit;

namespace Gitunia.Git.Tests.Watching;

[Trait("Os", "Platform")]
public class InotifyLimitTests
{
    [Theory]
    [InlineData(8192, 4096, 2048)]
    [InlineData(1024, 2048, 256)]
    [InlineData(8, 2048, 16)]
    [InlineData(524288, 2048, 2048)]
    public void GivenAWatchLimit_WhenTheCapIsComputed_ThenItIsAQuarterWithinTheConfiguredMaximum(
        int watches,
        int configured,
        int expected)
    {
        Assert.Equal(expected, InotifyLimit.DirectoryCap(watches, configured));
    }

    [Fact]
    public void GivenAnUnknownLimit_WhenTheCapIsComputed_ThenTheConfiguredValueStands()
    {
        Assert.Equal(2048, InotifyLimit.DirectoryCap(null, 2048));
    }
}
