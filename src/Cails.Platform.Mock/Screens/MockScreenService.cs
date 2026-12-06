using Cails.Platform.Abstractions.Screens;
using Cails.Platform.Abstractions.Screens.Types;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Platform.Mock.Screens;

/// <summary>
/// Headless in-memory implementation of <see cref="IScreenService"/> with deterministic 1080p primary monitor.
/// </summary>
public sealed class MockScreenService : IScreenService
{
    private readonly ScreenInfo[] _screens =
    [
        new ScreenInfo(
            Id: "mock-display-0",
            Bounds: new WindowBounds(0, 0, 1920, 1080),
            WorkArea: new WindowBounds(0, 0, 1920, 1040),
            ScaleFactor: 1.0,
            IsPrimary: true),
    ];

    /// <inheritdoc />
    public IReadOnlyList<ScreenInfo> GetAll() => _screens;

    /// <inheritdoc />
    public ScreenInfo GetPrimary() => _screens[0];
}
