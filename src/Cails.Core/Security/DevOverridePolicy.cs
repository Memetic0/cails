using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Cails.Core.Security.Types;

namespace Cails.Core.Security;

/// <summary>
/// Security policy governing when <c>CAILS_DEV_URL</c> / <c>--DEV_URL</c> overrides are permitted
/// and validating that dev-server origins are strictly loopback HTTP/HTTPS endpoints.
/// </summary>
public static class DevOverridePolicy
{
    /// <summary>
    /// Returns <see langword="true"/> only when the process entry assembly was compiled as a Debug build
    /// (with JIT tracking enabled or optimizations disabled). Fails closed to <see langword="false"/>.
    /// </summary>
    public static bool IsEntryAssemblyDebugBuild()
    {
        var entryAssembly = Assembly.GetEntryAssembly();
        if (entryAssembly is null)
        {
            return false;
        }

        var debuggable = entryAssembly.GetCustomAttribute<DebuggableAttribute>();
        if (debuggable is null)
        {
            return false;
        }

        return debuggable.IsJITTrackingEnabled
            || (debuggable.DebuggingFlags & DebuggableAttribute.DebuggingModes.DisableOptimizations) != 0;
    }

    /// <summary>
    /// Validates that <paramref name="raw"/> is an absolute HTTP or HTTPS URI targeting a loopback host
    /// (<c>localhost</c>, <c>127.0.0.1</c>, or <c>[::1]</c>) without embedded userinfo credentials.
    /// </summary>
    public static bool IsLoopbackHttpUri(string? raw, [NotNullWhen(true)] out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(raw) || !Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var parsed))
        {
            return false;
        }

        if (!IsLoopbackHttpUri(parsed))
        {
            return false;
        }

        uri = parsed;
        return true;
    }

    /// <summary>
    /// Validates that <paramref name="uri"/> is an absolute HTTP or HTTPS URI targeting a loopback host
    /// without embedded userinfo credentials.
    /// </summary>
    public static bool IsLoopbackHttpUri([NotNullWhen(true)] Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri)
        {
            return false;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return false;
        }

        return uri.IsLoopback;
    }

    /// <summary>
    /// Applies development-mode security relaxations and allowlists <paramref name="devUri"/> (plus its
    /// <c>localhost</c>/<c>127.0.0.1</c> loopback alias) after verifying loopback containment.
    /// </summary>
    public static void ApplySecurityOverrides(CailsSecurityOptions options, Uri devUri)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (!IsLoopbackHttpUri(devUri))
        {
            return;
        }

        options.IsDevelopment = true;
        options.EnableDevTools = true;
        options.IncludeExceptionDetails = true;

        AddOrigin(options, BridgeSecurityGuard.NormalizeOrigin(devUri));

        if (string.Equals(devUri.Host, "127.0.0.1", StringComparison.Ordinal))
        {
            var altUri = new UriBuilder(devUri) { Host = "localhost" }.Uri;
            AddOrigin(options, BridgeSecurityGuard.NormalizeOrigin(altUri));
        }
        else if (string.Equals(devUri.Host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            var altUri = new UriBuilder(devUri) { Host = "127.0.0.1" }.Uri;
            AddOrigin(options, BridgeSecurityGuard.NormalizeOrigin(altUri));
        }
    }

    private static void AddOrigin(CailsSecurityOptions options, string normalizedOrigin)
    {
        if (!string.IsNullOrEmpty(normalizedOrigin))
        {
            options.AllowedMessageOrigins.Add(normalizedOrigin);
            options.AllowedNavigationOrigins.Add(normalizedOrigin);
        }
    }
}
