using System.Diagnostics;
using System.Text;
using Cails.Cli.Packaging.Types;

namespace Cails.Cli.Packaging;

/// <summary>
/// Invokes or dry-runs OS code-signing and notarization hooks while strictly redacting secret environment values from logs.
/// </summary>
public static class SigningHookRunner
{
    private const string RedactedToken = "[REDACTED]";

    /// <summary>Runs or dry-runs signing hooks for <paramref name="artifactPath"/> using <paramref name="environment"/>.</summary>
    public static async Task<SigningResultInfo> ExecuteAsync(
        string artifactPath,
        PackageFormat format,
        IReadOnlyDictionary<string, string?>? environment = null,
        bool dryRun = false,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(artifactPath);
        var env = environment ?? CaptureProcessEnvironment();
        var effectiveDryRun = dryRun || string.Equals(GetEnv(env, "CAILS_SIGN_DRY_RUN"), "1", StringComparison.Ordinal);

        var secrets = CollectSecrets(env);
        var invocations = BuildInvocations(artifactPath, format, env);
        if (invocations.Count == 0)
        {
            return new SigningResultInfo(true, 0, [], "No signing environment variables configured; skipping signing hooks.");
        }

        var redactedCommands = new List<string>(invocations.Count);
        var log = new StringBuilder();

        foreach (var (fileName, arguments) in invocations)
        {
            var rawCommand = $"{fileName} {arguments}";
            var safeCommand = RedactSecrets(rawCommand, secrets);
            redactedCommands.Add(safeCommand);

            if (effectiveDryRun)
            {
                log.Append("[dry-run] ").AppendLine(safeCommand);
                continue;
            }

            var (exitCode, stdout, stderr) = await RunProcessAsync(fileName, arguments, ct).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(stdout)) { log.AppendLine(RedactSecrets(stdout, secrets)); }
            if (!string.IsNullOrWhiteSpace(stderr)) { log.AppendLine(RedactSecrets(stderr, secrets)); }

            if (exitCode != 0)
            {
                return new SigningResultInfo(false, exitCode, redactedCommands, log.ToString());
            }
        }

        return new SigningResultInfo(true, 0, redactedCommands, log.ToString());
    }

    /// <summary>Scrubs all secret values from <paramref name="text"/> replacing each with <c>[REDACTED]</c>.</summary>
    public static string RedactSecrets(string text, IReadOnlyList<string> secrets)
    {
        var result = text;
        foreach (var secret in secrets)
        {
            if (!string.IsNullOrEmpty(secret))
            {
                result = result.Replace(secret, RedactedToken, StringComparison.Ordinal);
            }
        }

        return result;
    }

    private static List<(string FileName, string Arguments)> BuildInvocations(
        string artifactPath,
        PackageFormat format,
        IReadOnlyDictionary<string, string?> env)
    {
        var list = new List<(string, string)>();
        if (format is PackageFormat.WindowsPortable or PackageFormat.WindowsNsis)
        {
            var cert = GetEnv(env, "CAILS_WINDOWS_SIGN_CERT");
            if (!string.IsNullOrWhiteSpace(cert))
            {
                var pwd = GetEnv(env, "CAILS_WINDOWS_SIGN_PASSWORD");
                var tsUrl = GetEnv(env, "CAILS_WINDOWS_TIMESTAMP_URL") ?? "http://timestamp.digicert.com";
                var pwdArg = !string.IsNullOrWhiteSpace(pwd) ? $" /p \"{pwd}\"" : string.Empty;
                list.Add(("signtool", $"sign /fd SHA256 /f \"{cert}\"{pwdArg} /tr \"{tsUrl}\" /td SHA256 \"{artifactPath}\""));
            }
        }
        else if (format is PackageFormat.MacApp or PackageFormat.MacDmg)
        {
            var identity = GetEnv(env, "CAILS_MACOS_SIGN_IDENTITY");
            if (!string.IsNullOrWhiteSpace(identity))
            {
                list.Add(("codesign", $"--force --deep --options runtime --timestamp --sign \"{identity}\" \"{artifactPath}\""));
            }

            var appleId = GetEnv(env, "CAILS_NOTARY_APPLE_ID");
            var notaryPwd = GetEnv(env, "CAILS_NOTARY_PASSWORD");
            var teamId = GetEnv(env, "CAILS_NOTARY_TEAM_ID");
            if (!string.IsNullOrWhiteSpace(appleId) && !string.IsNullOrWhiteSpace(notaryPwd) && !string.IsNullOrWhiteSpace(teamId))
            {
                list.Add(("xcrun", $"notarytool submit \"{artifactPath}\" --apple-id \"{appleId}\" --password \"{notaryPwd}\" --team-id \"{teamId}\" --wait"));
            }
        }

        return list;
    }

    private static List<string> CollectSecrets(IReadOnlyDictionary<string, string?> env)
    {
        var keys = new[] { "CAILS_WINDOWS_SIGN_PASSWORD", "CAILS_NOTARY_PASSWORD", "CAILS_WINDOWS_SIGN_CERT_BASE64" };
        var secrets = new List<string>();
        foreach (var key in keys)
        {
            var value = GetEnv(env, key);
            if (!string.IsNullOrWhiteSpace(value)) { secrets.Add(value); }
        }

        return secrets;
    }

    private static string? GetEnv(IReadOnlyDictionary<string, string?> env, string key)
        => env.TryGetValue(key, out var val) ? val : null;

    private static Dictionary<string, string?> CaptureProcessEnvironment()
    {
        var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string k) { dict[k] = entry.Value as string; }
        }

        return dict;
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)> RunProcessAsync(string fileName, string arguments, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(fileName, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start '{fileName}'.");
        var outTask = proc.StandardOutput.ReadToEndAsync(ct);
        var errTask = proc.StandardError.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct).ConfigureAwait(false);
        return (proc.ExitCode, await outTask.ConfigureAwait(false), await errTask.ConfigureAwait(false));
    }
}
