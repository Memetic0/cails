using Cails.Core.Security;

namespace Cails.Core.Hosting.Types;

/// <summary>
/// Configuration options governing application identity, single-instance locking, and shutdown behavior.
/// </summary>
public sealed class CailsAppOptions
{
    internal bool DevServerUriFromConfiguration { get; set; }

    internal bool DevBoundsFileFromConfiguration { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether <c>CAILS_DEV_URL</c>, <c>--DEV_URL</c>, and dev-bounds overrides
    /// are permitted. Defaults to <see langword="true"/> only for Debug entry assemblies and <see langword="false"/> in Release builds.
    /// </summary>
    public bool AllowDevServerOverride { get; set; } = DevOverridePolicy.IsEntryAssemblyDebugBuild();

    /// <summary>
    /// Gets or sets the unique reverse-DNS application identifier (used for single-instance locking).
    /// </summary>
    public string ApplicationId { get; set; } = "com.cails.app";

    /// <summary>
    /// Gets or sets the human-readable application name.
    /// </summary>
    public string ApplicationName { get; set; } = "CailsApp";

    /// <summary>
    /// Gets or sets a value indicating whether only a single process instance is permitted per <see cref="ApplicationId"/>.
    /// </summary>
    public bool SingleInstance { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the application exits automatically when its last open window closes.
    /// </summary>
    public bool QuitOnLastWindowClosed { get; set; } = true;

    /// <summary>
    /// Gets or sets an optional directory used to store single-instance lock and Unix domain socket files.
    /// </summary>
    public string? SingleInstanceSocketDirectory { get; set; }

    /// <summary>
    /// Gets or sets the optional frontend dev-server URI injected by <c>cails dev</c> via <c>CAILS_DEV_URL</c>.
    /// </summary>
    public Uri? DevServerUri { get; set; }

    /// <summary>
    /// Gets or sets the optional file path used to persist and restore main window bounds across <c>cails dev</c> restarts.
    /// </summary>
    public string? DevWindowBoundsFile { get; set; }

    /// <summary>
    /// Resolves the initial WebView URI, preferring <see cref="DevServerUri"/> when running under <c>cails dev</c>.
    /// </summary>
    public Uri ResolveInitialUri(Uri? productionFallback = null)
        => DevServerUri ?? productionFallback ?? new Uri("cails://app/index.html");
}
