using Cails.Core.Diagnostics;
using Cails.Core.Security.Types;
using Cails.Platform.Abstractions.WebView.Types;
using Microsoft.Extensions.Logging;

namespace Cails.Core.Security;

/// <summary>
/// Default <see cref="INavigationPolicy"/> blocking non-allowlisted origins and optionally delegating external links.
/// </summary>
public sealed class NavigationPolicy : INavigationPolicy
{
    private readonly CailsSecurityOptions _options;
    private readonly ILogger<NavigationPolicy> _logger;

    /// <summary>Initializes a new instance of the <see cref="NavigationPolicy"/> class.</summary>
    public NavigationPolicy(CailsSecurityOptions options, ILogger<NavigationPolicy> logger)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <inheritdoc />
    public void Evaluate(WebViewNavigationStartingEventArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);

        var origin = BridgeSecurityGuard.NormalizeOrigin(args.TargetUri);
        if (_options.AllowedNavigationOrigins.Contains(origin))
        {
            return;
        }

        args.Cancel = true;
        _logger.NavigationBlocked(args.TargetUri.ToString(), args.WindowId);

        if (args.IsMainFrame
            && _options.ExternalNavigationHandler is not null
            && (string.Equals(args.TargetUri.Scheme, "https", StringComparison.OrdinalIgnoreCase)
                || string.Equals(args.TargetUri.Scheme, "http", StringComparison.OrdinalIgnoreCase)))
        {
            _options.ExternalNavigationHandler(args.TargetUri);
        }
    }
}
