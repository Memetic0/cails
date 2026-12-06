using Cails.Platform.Abstractions.Tray;
using Cails.Platform.Abstractions.Tray.Types;

namespace Cails.Platform.MacOS.Services;

/// <summary>
/// macOS tray service scaffold (full NSStatusBar integration completed in Phase 5).
/// </summary>
public sealed class MacOSTrayService : ITrayService
{
    /// <inheritdoc />
    public bool HasActiveIcon => false;

    /// <inheritdoc />
    public ITrayHandle Create(TrayOptions options)
        => throw new NotSupportedException("macOS NSStatusBar tray integration is implemented in Phase 5.");
}
