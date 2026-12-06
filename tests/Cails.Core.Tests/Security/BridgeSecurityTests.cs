using Cails.Core.Security;
using Cails.Core.Security.Types;
using Cails.Platform.Abstractions.WebView.Types;
using Cails.Platform.Abstractions.Windowing.Types;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Cails.Core.Tests.Security;

public sealed class BridgeSecurityTests
{
    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }

    [Fact]
    public void BridgeSecurityGuardRejectsEvilOriginAndLogsWarning()
    {
        var logger = new CapturingLogger<BridgeSecurityGuard>();
        var guard = new BridgeSecurityGuard(new CailsSecurityOptions(), logger);

        Assert.True(guard.IsOriginAllowed("w1", new Uri("cails://app/index.html")));
        Assert.True(guard.IsOriginAllowed("w1", new Uri("https://cails.localhost/app")));
        Assert.False(guard.IsOriginAllowed("w1", new Uri("https://evil.example/exploit")));

        Assert.Contains(logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains("evil.example", StringComparison.Ordinal));
    }

    [Fact]
    public void NavigationPolicyBlocksArbitraryHttpAndFileUrlsUnlessAllowlisted()
    {
        var externalOpened = new List<Uri>();
        var options = new CailsSecurityOptions { ExternalNavigationHandler = uri => externalOpened.Add(uri) };
        options.AllowedNavigationOrigins.Add("http://localhost:5173");

        var logger = new CapturingLogger<NavigationPolicy>();
        var policy = new NavigationPolicy(options, logger);

        var allowedApp = new WebViewNavigationStartingEventArgs("w1", new Uri("cails://app/home"), true);
        policy.Evaluate(allowedApp);
        Assert.False(allowedApp.Cancel);

        var allowedDev = new WebViewNavigationStartingEventArgs("w1", new Uri("http://localhost:5173/"), true);
        policy.Evaluate(allowedDev);
        Assert.False(allowedDev.Cancel);

        var blockedHttp = new WebViewNavigationStartingEventArgs("w1", new Uri("https://untrusted.example/"), true);
        policy.Evaluate(blockedHttp);
        Assert.True(blockedHttp.Cancel);
        Assert.Single(externalOpened, new Uri("https://untrusted.example/"));

        var blockedFile = new WebViewNavigationStartingEventArgs("w1", new Uri("file:///etc/passwd"), true);
        policy.Evaluate(blockedFile);
        Assert.True(blockedFile.Cancel);
        Assert.Single(externalOpened); // file:// must never be handed off as external http(s) link
    }

    [Fact]
    public void DevToolsAreDisabledByDefaultInReleaseConfiguration()
    {
        var securityDefaults = new CailsSecurityOptions();
        var windowDefaults = new WindowOptions();
        Assert.False(securityDefaults.EnableDevTools);
        Assert.False(windowDefaults.EnableDevTools);
    }
}
