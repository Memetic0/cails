using Cails.Core.Bridge.Bootstrap;
using Cails.Core.Security;
using Cails.Core.Security.Types;
using Cails.Platform.Abstractions.WebView.Types;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Cails.Core.Tests.Security;

public sealed class NavigationAndBootstrapIsolationTests
{
    [Fact]
    public void NavigationPolicySuppressesExternalNavigationHandlerForSubframes()
    {
        var delegated = new List<Uri>();
        var options = new CailsSecurityOptions
        {
            ExternalNavigationHandler = uri => delegated.Add(uri),
        };
        var policy = new NavigationPolicy(options, NullLogger<NavigationPolicy>.Instance);

        var subframeArgs = new WebViewNavigationStartingEventArgs("w1", new Uri("https://evil.example/popup"), isMainFrame: false);
        policy.Evaluate(subframeArgs);

        Assert.True(subframeArgs.Cancel);
        Assert.Empty(delegated);

        var mainFrameArgs = new WebViewNavigationStartingEventArgs("w1", new Uri("https://docs.example/page"), isMainFrame: true);
        policy.Evaluate(mainFrameArgs);

        Assert.True(mainFrameArgs.Cancel);
        Assert.Single(delegated, new Uri("https://docs.example/page"));
    }

    [Fact]
    public void RuntimeBootstrapScriptEmbedsNormalizedAllowedOriginsPrefix()
    {
        var script = RuntimeBootstrapScript.GetSource(["CAILS://APP/", "http://127.0.0.1:5173/"]);
        Assert.StartsWith("window.__cails_allowed_origins=[\"cails://app\",\"http://127.0.0.1:5173\"];\n", script, StringComparison.Ordinal);
        Assert.EndsWith(RuntimeBootstrapScript.GetSource(), script, StringComparison.Ordinal);
    }
}
