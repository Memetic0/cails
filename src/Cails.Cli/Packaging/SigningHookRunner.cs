using System.Diagnostics;
using System.Text;
using Cails.Cli.Packaging.Types;

namespace Cails.Cli.Packaging;

/// <summary>
/// Invokes or dry-runs OS code-signing and notarization hooks using argv-safe invocation and secret-free command lines.
/// </summary>
public static class SigningHookRunner
{
    /// <summary>Runs or dry-runs signing hooks for <paramref name="artifactPath"/> using <paramref name="environment"/>.</summary>
    public static async Task<SigningResultInfo> ExecuteAsync(
        string artifactPath,
        PackageFormat format,
        IReadOnlyDictionary<string, string?>? environment = null,
        bool dryRun = false,
        string? entitlementsPath = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(artifactPath);
        var env = environment ?? CaptureProcessEnvironment();
        var effectiveDryRun = dryRun || string.Equals(SigningInvocationBuilder.GetEnv(env, "CAILS_SIGN_DRY_RUN"), "1", StringComparison.Ordinal);

        var secrets = CollectSecrets(env);
        SigningCertificateScope? certScope = null;
        try
        {
            var (invocations, validationError) = SigningInvocationBuilder.Build(
                artifactPath, format, env, effectiveDryRun, entitlementsPath, out certScope);
            if (validationError is not null)
            {
                return new SigningResultInfo(false, 2, [], validationError);
            }

            if (invocations.Count == 0)
            {
                return new SigningResultInfo(true, 0, [], "No signing environment variables configured; skipping signing hooks.");
            }

            var redactedCommands = new List<string>(invocations.Count);
            var log = new StringBuilder();
            foreach (var invocation in invocations)
            {
                var safeCommand = RedactSecrets(invocation.DisplayCommand, secrets);
                redactedCommands.Add(safeCommand);
                if (effectiveDryRun)
                {
                    log.Append("[dry-run] ").AppendLine(safeCommand);
                    continue;
                }

                var (exitCode, stdout, stderr) = await RunProcessAsync(invocation, ct).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(stdout)) { log.AppendLine(RedactSecrets(stdout, secrets)); }
                if (!string.IsNullOrWhiteSpace(stderr)) { log.AppendLine(RedactSecrets(stderr, secrets)); }
                if (exitCode != 0)
                {
                    return new SigningResultInfo(false, exitCode, redactedCommands, log.ToString());
                }
            }

            return new SigningResultInfo(true, 0, redactedCommands, log.ToString());
        }
        finally
        {
            certScope?.Dispose();
        }
    }

    /// <summary>Scrubs all secret values from <paramref name="text"/> replacing each with <c>[REDACTED]</c>.</summary>
    public static string RedactSecrets(string text, IReadOnlyList<string> secrets)
    {
        var result = text;
        foreach (var secret in secrets)
        {
            if (!string.IsNullOrEmpty(secret))
            {
                result = result.Replace(secret, SigningInvocationBuilder.RedactedToken, StringComparison.Ordinal);
            }
        }

        return result;
    }

    private static List<string> CollectSecrets(IReadOnlyDictionary<string, string?> env)
    {
        var keys = new[] { "CAILS_WINDOWS_SIGN_PASSWORD", "CAILS_NOTARY_PASSWORD", "CAILS_WINDOWS_SIGN_CERT_BASE64" };
        var secrets = new List<string>();
        foreach (var key in keys)
        {
            var value = SigningInvocationBuilder.GetEnv(env, key);
            if (!string.IsNullOrWhiteSpace(value)) { secrets.Add(value); }
        }

        return secrets;
    }

    private static Dictionary<string, string?> CaptureProcessEnvironment()
    {
        var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Collections.DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string k) { dict[k] = entry.Value as string; }
        }

        return dict;
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)> RunProcessAsync(SigningInvocationInfo invocation, CancellationToken ct)
    {
        var psi = new ProcessStartInfo(invocation.FileName)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in invocation.ArgumentList) { psi.ArgumentList.Add(arg); }
        if (invocation.ExtraEnvironment is not null)
        {
            foreach (var (k, v) in invocation.ExtraEnvironment) { psi.Environment[k] = v; }
        }

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start '{invocation.FileName}'.");
        var outTask = proc.StandardOutput.ReadToEndAsync(ct);
        var errTask = proc.StandardError.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct).ConfigureAwait(false);
        return (proc.ExitCode, await outTask.ConfigureAwait(false), await errTask.ConfigureAwait(false));
    }
}
