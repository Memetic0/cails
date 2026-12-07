using Cails.Core.Hosting.Types;
using Cails.Core.Security;
using Microsoft.Extensions.Configuration;

namespace Cails.Core.Hosting;

internal static class CailsOptionsConfigurationReader
{
    private const string DefaultApplicationId = "com.cails.app";
    private const string DefaultApplicationName = "CailsApp";

    public static void Apply(ConfigurationManager configuration, CailsAppOptions options, bool onlyIfUnset = false)
    {
        var appId = configuration["Cails:ApplicationId"];
        if (!string.IsNullOrWhiteSpace(appId) && (!onlyIfUnset || options.ApplicationId == DefaultApplicationId))
        {
            options.ApplicationId = appId;
        }

        var appName = configuration["Cails:ApplicationName"];
        if (!string.IsNullOrWhiteSpace(appName) && (!onlyIfUnset || options.ApplicationName == DefaultApplicationName))
        {
            options.ApplicationName = appName;
        }

        if (bool.TryParse(configuration["Cails:SingleInstance"], out var singleInstance) && !onlyIfUnset)
        {
            options.SingleInstance = singleInstance;
        }

        if (bool.TryParse(configuration["Cails:QuitOnLastWindowClosed"], out var quitOnLast) && !onlyIfUnset)
        {
            options.QuitOnLastWindowClosed = quitOnLast;
        }

        // Configuration/env may only tighten (disable) dev overrides, never force-enable them in Release builds.
        var allowDevRaw = configuration["ALLOW_DEV_URL"] ?? configuration["Cails:AllowDevServerOverride"];
        if (bool.TryParse(allowDevRaw, out var allowDevConfigured) && !allowDevConfigured)
        {
            options.AllowDevServerOverride = false;
        }

        if (!options.AllowDevServerOverride)
        {
            if (options.DevServerUriFromConfiguration)
            {
                options.DevServerUri = null;
                options.DevServerUriFromConfiguration = false;
            }

            if (options.DevBoundsFileFromConfiguration)
            {
                options.DevWindowBoundsFile = null;
                options.DevBoundsFileFromConfiguration = false;
            }

            return;
        }

        var devUrlRaw = configuration["DEV_URL"] ?? configuration["Cails:DevUrl"];
        if (!string.IsNullOrWhiteSpace(devUrlRaw)
            && (!onlyIfUnset || options.DevServerUri is null)
            && DevOverridePolicy.IsLoopbackHttpUri(devUrlRaw, out var devUri))
        {
            options.DevServerUri = devUri;
            options.DevServerUriFromConfiguration = true;
        }
        else if (options.DevServerUri is not null && !DevOverridePolicy.IsLoopbackHttpUri(options.DevServerUri))
        {
            options.DevServerUri = null;
            options.DevServerUriFromConfiguration = false;
        }

        var boundsFile = configuration["DEV_BOUNDS_FILE"] ?? configuration["Cails:DevBoundsFile"];
        if (!string.IsNullOrWhiteSpace(boundsFile) && (!onlyIfUnset || string.IsNullOrWhiteSpace(options.DevWindowBoundsFile)))
        {
            options.DevWindowBoundsFile = boundsFile;
            options.DevBoundsFileFromConfiguration = true;
        }
    }
}
