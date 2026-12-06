using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Tray.Types;

namespace Cails.Platform.Windows.Services;

/// <summary>
/// Windows tray service scaffold (full Shell_NotifyIconW integration completed in Phase 5).
/// </summary>
public sealed class WindowsTrayService : ITrayService
{
    /// <inheritdoc />
    public bool HasActiveIcon => false;

    /// <inheritdoc />
    public ITrayHandle Create(TrayOptions options)
        => throw new NotSupportedException("Windows Shell_NotifyIconW tray integration is implemented in Phase 5.");
}
