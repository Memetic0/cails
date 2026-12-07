using Cails.Core.Hosting.Types;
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

        var devUrlRaw = configuration["DEV_URL"] ?? configuration["Cails:DevUrl"];
        if (!string.IsNullOrWhiteSpace(devUrlRaw)
            && (!onlyIfUnset || options.DevServerUri is null)
            && Uri.TryCreate(devUrlRaw, UriKind.Absolute, out var devUri)
            && (string.Equals(devUri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || string.Equals(devUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            options.DevServerUri = devUri;
        }

        var boundsFile = configuration["DEV_BOUNDS_FILE"] ?? configuration["Cails:DevBoundsFile"];
        if (!string.IsNullOrWhiteSpace(boundsFile) && (!onlyIfUnset || string.IsNullOrWhiteSpace(options.DevWindowBoundsFile)))
        {
            options.DevWindowBoundsFile = boundsFile;
        }
    }
}
