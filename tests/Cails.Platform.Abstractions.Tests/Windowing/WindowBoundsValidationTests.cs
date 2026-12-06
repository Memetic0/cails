using Cails.Platform.Abstractions.Windowing.Types;
using Xunit;

namespace Cails.Platform.Abstractions.Tests.Windowing;

public sealed class WindowBoundsValidationTests
{
    [Theory]
    [InlineData(0, 768)]
    [InlineData(-10, 768)]
    [InlineData(1024, 0)]
    [InlineData(1024, -1)]
    public void WindowBoundsValidateRejectsNonPositiveDimensions(int width, int height)
    {
        var bounds = new WindowBounds(0, 0, width, height);
        Assert.Throws<ArgumentOutOfRangeException>(() => bounds.Validate());
    }

    [Theory]
    [InlineData(0, 600, null, null, null, null)]
    [InlineData(800, 0, null, null, null, null)]
    [InlineData(-5, 600, null, null, null, null)]
    [InlineData(800, 600, 0, null, null, null)]
    [InlineData(800, 600, null, -1, null, null)]
    [InlineData(800, 600, 500, null, 400, null)]
    [InlineData(800, 600, null, 500, null, 300)]
    public void WindowOptionsValidateRejectsInvalidBoundsAndConstraints(
        int width,
        int height,
        int? minW,
        int? minH,
        int? maxW,
        int? maxH)
    {
        var opts = new WindowOptions(
            Title: "Invalid",
            Width: width,
            Height: height,
            MinWidth: minW,
            MinHeight: minH,
            MaxWidth: maxW,
            MaxHeight: maxH);

        Assert.Throws<ArgumentOutOfRangeException>(() => opts.Validate());
    }
}
