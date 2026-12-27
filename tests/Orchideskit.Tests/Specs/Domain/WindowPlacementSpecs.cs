using Avalonia;
using Xunit;

namespace Orchideskit.Tests.Specs.Domain;

public sealed class WindowPlacementSpecs
{
    private static readonly Size MinimumWindow = new(720, 600);

    [Theory]
    [InlineData(0, 0, 1920, 1080, 1.0, 1280, 800, 1280, 800)]
    [InlineData(0, 0, 1920, 1080, 1.5, 1400, 900, 1264, 672)]
    [InlineData(0, 0, 1280, 720, 1.0, 1280, 800, 1264, 672)]
    [InlineData(0, 0, 800, 650, 1.0, 1280, 800, 784, 602)]
    [InlineData(0, 0, 640, 480, 1.0, 1280, 800, 720, 600)]
    public void FitRespectsDisplayWorkAreaScalingAndMinimumSize(
        int areaX, int areaY, int areaW, int areaH, double scale,
        double savedW, double savedH, double expectedW, double expectedH)
    {
        var saved = new WindowPlacement(areaX + 10, areaY + 10, savedW, savedH, Maximized: true, ListShare: 0.35);
        var fitted = saved.Fit(new PixelRect(areaX, areaY, areaW, areaH), scale, MinimumWindow);

        Assert.Equal(expectedW, fitted.Width);
        Assert.Equal(expectedH, fitted.Height);
        Assert.True(fitted.Maximized);
        Assert.Equal(0.35, fitted.ListShare);
    }

    [Theory]
    [InlineData(-1920, 0, 1920, 1080, -3500, -400, -1920, 0)]
    [InlineData(100, 50, 1600, 1000, 5000, 5000, 404, 202)]
    public void FitClampsOffScreenCoordinatesIntoAvailableWorkArea(
        int areaX, int areaY, int areaW, int areaH,
        int savedX, int savedY, int expectedX, int expectedY)
    {
        var saved = new WindowPlacement(savedX, savedY, 1280, 800, Maximized: false, ListShare: null);
        var fitted = saved.Fit(new PixelRect(areaX, areaY, areaW, areaH), 1.0, MinimumWindow);

        Assert.Equal(expectedX, fitted.X);
        Assert.Equal(expectedY, fitted.Y);
        Assert.False(fitted.Maximized);
        Assert.Null(fitted.ListShare);
    }
}
