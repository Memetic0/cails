using System.Text.RegularExpressions;

namespace Cails.Cli.Manifest;

/// <summary>
/// Validates <see cref="CailsProjectManifest"/> instances against the <c>cails.v1</c> schema contract.
/// </summary>
public static partial class ManifestValidator
{
    private static readonly HashSet<string> SupportedPackageManagers = new(StringComparer.OrdinalIgnoreCase)
    {
        "npm",
        "pnpm",
        "bun",
        "yarn",
    };

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_-]*(\\.[A-Za-z0-9_-]+)+$", RegexOptions.CultureInvariant)]
    private static partial Regex ReverseDnsRegex();

    /// <summary>Validates <paramref name="manifest"/> and returns human-friendly property-path errors.</summary>
    public static ManifestValidationResult Validate(string manifestPath, CailsProjectManifest? manifest)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);

        if (manifest is null)
        {
            return new ManifestValidationResult(
                manifestPath,
                null,
                [$"Invalid cails.json at '{manifestPath}': root JSON value must be an object."]);
        }

        var errors = new List<string>();
        RequireNonEmpty(errors, manifestPath, "$.name", manifest.Name);

        if (string.IsNullOrWhiteSpace(manifest.Identifier) || !ReverseDnsRegex().IsMatch(manifest.Identifier))
        {
            errors.Add(
                $"Invalid cails.json at '{manifestPath}': property '$.identifier' must be a valid reverse-DNS identifier (e.g., 'com.example.myapp').");
        }

        RequireNonEmpty(errors, manifestPath, "$.version", manifest.Version);

        if (manifest.Backend is null)
        {
            errors.Add($"Invalid cails.json at '{manifestPath}': required object property '$.backend' is missing.");
        }
        else
        {
            RequireNonEmpty(errors, manifestPath, "$.backend.project", manifest.Backend.Project);
            if (!string.IsNullOrWhiteSpace(manifest.Backend.Project)
                && !manifest.Backend.Project.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(
                    $"Invalid cails.json at '{manifestPath}': property '$.backend.project' must reference a '.csproj' file.");
            }
        }

        if (manifest.Frontend is null)
        {
            errors.Add($"Invalid cails.json at '{manifestPath}': required object property '$.frontend' is missing.");
        }
        else
        {
            RequireNonEmpty(errors, manifestPath, "$.frontend.dir", manifest.Frontend.Dir);
            RequireNonEmpty(errors, manifestPath, "$.frontend.buildCommand", manifest.Frontend.BuildCommand);
            RequireNonEmpty(errors, manifestPath, "$.frontend.devCommand", manifest.Frontend.DevCommand);
            RequireNonEmpty(errors, manifestPath, "$.frontend.distDir", manifest.Frontend.DistDir);
            RequireNonEmpty(errors, manifestPath, "$.frontend.bindingsOutDir", manifest.Frontend.BindingsOutDir);

            if (string.IsNullOrWhiteSpace(manifest.Frontend.PackageManager)
                || !SupportedPackageManagers.Contains(manifest.Frontend.PackageManager))
            {
                errors.Add(
                    $"Invalid cails.json at '{manifestPath}': property '$.frontend.packageManager' must be one of: npm, pnpm, bun, yarn.");
            }
        }

        return new ManifestValidationResult(manifestPath, errors.Count == 0 ? manifest : null, errors);
    }

    private static void RequireNonEmpty(List<string> errors, string manifestPath, string jsonPath, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add($"Invalid cails.json at '{manifestPath}': required property '{jsonPath}' must be a non-empty string.");
        }
    }
}
