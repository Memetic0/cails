using Cails.Platform.Abstractions.WebView.Types;

namespace Cails.Core.Security;

/// <summary>
/// Evaluates WebView navigation requests and blocks untrusted external redirects by default.
/// </summary>
public interface INavigationPolicy
{
    /// <summary>
    /// Evaluates <paramref name="args"/>, setting <see cref="WebViewNavigationStartingEventArgs.Cancel"/> when disallowed.
    /// </summary>
    /// <param name="args">Navigation event arguments.</param>
    void Evaluate(WebViewNavigationStartingEventArgs args);
}
