using Cails.Core.Diagnostics;
using Cails.Core.Security.Types;
using Microsoft.Extensions.Logging;

namespace Cails.Core.Security;

/// <summary>
/// Default <see cref="IBridgeSecurityGuard"/> normalizing and matching <c>scheme://host[:port]</c> origins.
/// </summary>
public sealed class BridgeSecurityGuard : IBridgeSecurityGuard
{
    private readonly CailsSecurityOptions _options;
    private readonly ILogger<BridgeSecurityGuard> _logger;

    /// <summary>Initializes a new instance of the <see cref="BridgeSecurityGuard"/> class.</summary>
    public BridgeSecurityGuard(CailsSecurityOptions options, ILogger<BridgeSecurityGuard> logger)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public bool IsOriginAllowed(string windowId, Uri sourceOrigin)
    {
        ArgumentNullException.ThrowIfNull(sourceOrigin);

        var normalized = NormalizeOrigin(sourceOrigin);
        if (_options.AllowedMessageOrigins.Contains(normalized))
        {
            return true;
        }

        _logger.UntrustedOriginMessageDropped(normalized, windowId);
        return false;
    }

    internal static string NormalizeOrigin(Uri uri)
    {
        if (!uri.IsAbsoluteUri)
        {
            return string.Empty;
        }

        var defaultPort = uri.IsDefaultPort || uri.Port <= 0;
        return defaultPort
            ? $"{uri.Scheme.ToLowerInvariant()}://{uri.Host.ToLowerInvariant()}"
            : $"{uri.Scheme.ToLowerInvariant()}://{uri.Host.ToLowerInvariant()}:{uri.Port}";
    }
}
