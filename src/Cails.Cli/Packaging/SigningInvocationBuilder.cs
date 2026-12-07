using Cails.Cli.Packaging.Types;

namespace Cails.Cli.Packaging;

/// <summary>
/// Constructs argv-safe signing and notarization tool invocations without exposing secrets on process command lines.
/// </summary>
internal static class SigningInvocationBuilder
{
    internal const string RedactedToken = "[REDACTED]";
    private const string DefaultTimestampUrl = "https://timestamp.digicert.com";

    public static (List<SigningInvocationInfo> Invocations, string? Error) Build(
        string artifactPath,
        PackageFormat format,
        IReadOnlyDictionary<string, string?> env,
        bool dryRun,
        string? entitlementsPath,
        out SigningCertificateScope? certScope)
    {
        certScope = null;
        var list = new List<SigningInvocationInfo>();

        if (format is PackageFormat.WindowsPortable or PackageFormat.WindowsNsis or PackageFormat.WindowsMsix)
        {
            return BuildWindows(artifactPath, env, dryRun, list, out certScope);
        }

        if (format is PackageFormat.MacApp or PackageFormat.MacDmg)
        {
            BuildMacOS(artifactPath, format, env, entitlementsPath, list);
        }

        return (list, null);
    }

    private static (List<SigningInvocationInfo>, string?) BuildWindows(
        string artifactPath,
        IReadOnlyDictionary<string, string?> env,
        bool dryRun,
        List<SigningInvocationInfo> list,
        out SigningCertificateScope? certScope)
    {
        certScope = null;
        var thumbprint = GetEnv(env, "CAILS_WINDOWS_SIGN_THUMBPRINT");
        var certBase64 = GetEnv(env, "CAILS_WINDOWS_SIGN_CERT_BASE64");
        var certPath = GetEnv(env, "CAILS_WINDOWS_SIGN_CERT");
        if (string.IsNullOrWhiteSpace(thumbprint) && string.IsNullOrWhiteSpace(certBase64) && string.IsNullOrWhiteSpace(certPath))
        {
            return (list, null);
        }

        var tsUrl = GetEnv(env, "CAILS_WINDOWS_TIMESTAMP_URL") ?? DefaultTimestampUrl;
        if (!Uri.TryCreate(tsUrl, UriKind.Absolute, out var tsUri)
            || !string.Equals(tsUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return (list, $"Invalid CAILS_WINDOWS_TIMESTAMP_URL '{tsUrl}'. Only https:// RFC 3161 timestamp servers are permitted.");
        }

        string effectiveThumbprint;
        if (!string.IsNullOrWhiteSpace(thumbprint))
        {
            effectiveThumbprint = thumbprint.Trim();
        }
        else if (dryRun)
        {
            effectiveThumbprint = RedactedToken;
        }
        else
        {
            certScope = SigningCertificateScope.Acquire(certBase64, certPath, GetEnv(env, "CAILS_WINDOWS_SIGN_PASSWORD"));
            effectiveThumbprint = certScope.Thumbprint;
        }

        var args = new[] { "sign", "/fd", "SHA256", "/sha1", effectiveThumbprint, "/tr", tsUrl, "/td", "SHA256", artifactPath };
        var display = $"signtool sign /fd SHA256 /sha1 {effectiveThumbprint} /tr \"{tsUrl}\" /td SHA256 \"{artifactPath}\"";
        list.Add(new SigningInvocationInfo("signtool", args, display));
        return (list, null);
    }

    private static void BuildMacOS(
        string artifactPath,
        PackageFormat format,
        IReadOnlyDictionary<string, string?> env,
        string? entitlementsPath,
        List<SigningInvocationInfo> list)
    {
        var identity = GetEnv(env, "CAILS_MACOS_SIGN_IDENTITY");
        if (!string.IsNullOrWhiteSpace(identity))
        {
            var args = new List<string> { "--force", "--options", "runtime", "--timestamp" };
            var entDisplay = string.Empty;
            if (format == PackageFormat.MacApp && !string.IsNullOrWhiteSpace(entitlementsPath) && File.Exists(entitlementsPath))
            {
                args.Add("--entitlements");
                args.Add(entitlementsPath);
                entDisplay = $" --entitlements \"{entitlementsPath}\"";
            }

            args.Add("--sign");
            args.Add(identity);
            args.Add(artifactPath);
            list.Add(new SigningInvocationInfo(
                "codesign",
                args,
                $"codesign --force --options runtime --timestamp{entDisplay} --sign \"{identity}\" \"{artifactPath}\""));
        }

        var keychainProfile = GetEnv(env, "CAILS_NOTARY_KEYCHAIN_PROFILE");
        var appleId = GetEnv(env, "CAILS_NOTARY_APPLE_ID");
        var notaryPwd = GetEnv(env, "CAILS_NOTARY_PASSWORD");
        var teamId = GetEnv(env, "CAILS_NOTARY_TEAM_ID");

        if (!string.IsNullOrWhiteSpace(keychainProfile))
        {
            var args = new[] { "notarytool", "submit", artifactPath, "--keychain-profile", keychainProfile, "--wait" };
            list.Add(new SigningInvocationInfo(
                "xcrun",
                args,
                $"xcrun notarytool submit \"{artifactPath}\" --keychain-profile \"{keychainProfile}\" --wait"));
        }
        else if (!string.IsNullOrWhiteSpace(appleId) && !string.IsNullOrWhiteSpace(notaryPwd) && !string.IsNullOrWhiteSpace(teamId))
        {
            var args = new[]
            {
                "notarytool", "submit", artifactPath,
                "--apple-id", appleId,
                "--password", "@env:CAILS_NOTARY_PASSWORD",
                "--team-id", teamId,
                "--wait",
            };
            var extraEnv = new Dictionary<string, string>(StringComparer.Ordinal) { ["CAILS_NOTARY_PASSWORD"] = notaryPwd };
            var display = $"xcrun notarytool submit \"{artifactPath}\" --apple-id \"{appleId}\" --password {RedactedToken} --team-id \"{teamId}\" --wait";
            list.Add(new SigningInvocationInfo("xcrun", args, display, extraEnv));
        }
    }

    internal static string? GetEnv(IReadOnlyDictionary<string, string?> env, string key)
        => env.TryGetValue(key, out var val) ? val : null;
}
