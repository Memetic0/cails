namespace Cails.Core.Security;

/// <summary>
/// Validates that incoming WebView bridge messages originate strictly from trusted application origins.
/// </summary>
public interface IBridgeSecurityGuard
{
    /// <summary>
    /// Returns <see langword="true"/> if <paramref name="sourceOrigin"/> is permitted to invoke the C# bridge.
    /// </summary>
    /// <param name="windowId">Identifier of the window that received the message.</param>
    /// <param name="sourceOrigin">Origin URI reported by the native WebView.</param>
    bool IsOriginAllowed(string windowId, Uri sourceOrigin);
}
