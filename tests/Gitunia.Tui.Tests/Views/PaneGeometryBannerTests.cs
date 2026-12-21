using Gitunia.Tui.Rendering.Screen;
using Gitunia.Tui.Tests.Fakes;
using Gitunia.Tui.Views;
using Xunit;

namespace Gitunia.Tui.Tests.Views;

public class PaneGeometryBannerTests
{
    [Theory]
    [InlineData(29, true, 28)]
    [InlineData(29, false, 29)]
    [InlineData(ScreenLayout.MinimumHeightWithBanner - 1, true, ScreenLayout.MinimumHeightWithBanner - 1)]
    public void GivenAnOperation_WhenAskingForTheFrameHeight_ThenTheBannerRowIsTakenOffOnlyOnATallEnoughScreen(
        int height,
        bool hasBanner,
        int expected)
    {
        var geometry = Geometry(height, hasBanner);

        Assert.Equal(expected, geometry.FrameHeight);
    }

    [Fact]
    public void GivenAnOperation_WhenAskingForTheRects_ThenTheGraphAndTheWorkingDividerAreOneRowShorter()
    {
        var plain = Geometry(29, false);
        var banner = Geometry(29, true);

        Assert.Equal(plain.Rects().Graph.Height - 1, banner.Rects().Graph.Height);
        Assert.Equal(plain.WorkingDividerRect().Height - 1, banner.WorkingDividerRect().Height);
        Assert.True(banner.WorkingRects().Message.Y + banner.WorkingRects().Message.Height <= banner.FrameHeight - 1);
    }

    [Theory]
    [InlineData(30, false, 29, 2)]
    [InlineData(30, true, 28, 2)]
    [InlineData(29, false, 29, 1)]
    public void GivenATallScreenOfMediumWidth_WhenAskingForTheFrameHeight_ThenTheStatusBarsSecondRowIsTakenOffToo(
        int height,
        bool hasBanner,
        int expectedFrame,
        int expectedStatusRows)
    {
        var geometry = Geometry(height, hasBanner);

        Assert.Equal(expectedFrame, geometry.FrameHeight);
        Assert.Equal(expectedStatusRows, geometry.StatusRows);
    }

    private static PaneGeometry Geometry(int height, bool hasBanner) =>
        FakePaneGeometry.Of(new FakePaneChrome(new ScreenSize(120, height)), hasBanner);
}
