namespace Cails.Core.Security.Types;

/// <summary>
/// Security policy options governing trusted bridge origins, navigation allowlists, CSP, DevTools, and error redaction.
/// </summary>
public sealed class CailsSecurityOptions
{
    /// <summary>Gets the allowlisted origins permitted to send bridge <c>postMessage</c> frames.</summary>
    public ISet<string> AllowedMessageOrigins { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "cails://app",
        "https://cails.localhost",
    };

    /// <summary>Gets the allowlisted origins permitted for top-level WebView navigation.</summary>
    public ISet<string> AllowedNavigationOrigins { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "cails://app",
        "https://cails.localhost",
    };

    /// <summary>Gets or sets a value indicating whether the host runs in Development mode (e.g., <c>cails dev</c>).</summary>
    public bool IsDevelopment { get; set; }

    /// <summary>Gets or sets a value indicating whether WebView DevTools are enabled (defaults to <see langword="false"/> in Release).</summary>
    public bool EnableDevTools { get; set; }

    /// <summary>Gets or sets a value indicating whether unhandled exception messages and stack traces are exposed over the bridge.</summary>
    public bool IncludeExceptionDetails { get; set; }

    /// <summary>Gets or sets an optional callback invoked when a blocked external HTTP/HTTPS navigation is handed off to the OS browser.</summary>
    public Action<Uri>? ExternalNavigationHandler { get; set; }
}
