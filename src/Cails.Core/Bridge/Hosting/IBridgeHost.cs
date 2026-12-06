using Cails.Platform.Abstractions.Windowing;

namespace Cails.Core.Bridge.Hosting;

/// <summary>
/// Coordinates binding of the in-memory asset pipeline, security policies, DocumentStart bootstrap script,
/// RPC router, event bus, and window-close cancellation cleanup onto desktop windows.
/// </summary>
public interface IBridgeHost : IDisposable
{
    /// <summary>
    /// Attaches bridge handlers, asset pipeline interception, security guards, and DocumentStart bootstrap to <paramref name="window"/>.
    /// </summary>
    /// <param name="window">Target desktop window handle.</param>
    void AttachWindow(IWindowHandle window);
}
