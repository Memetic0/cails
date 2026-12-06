using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Tray.Types;

namespace Cails.Platform.Linux.Services;

/// <summary>
/// Linux StatusNotifierItem tray service scaffold (full D-Bus SNI integration completed in Phase 5).
/// </summary>
public sealed class LinuxTrayService : ITrayService
{
    /// <inheritdoc />
    public bool HasActiveIcon => false;

    /// <inheritdoc />
    public ITrayHandle Create(TrayOptions options)
        => throw new NotSupportedException("Linux StatusNotifierItem tray integration is implemented in Phase 5.");
}
