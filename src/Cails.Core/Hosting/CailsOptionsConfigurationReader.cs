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
    }
}
