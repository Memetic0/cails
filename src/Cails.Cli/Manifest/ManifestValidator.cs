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

    /// <summary>Returns <see langword="true"/> when <paramref name="value"/> is a valid reverse-DNS identifier.</summary>
    public static bool IsValidIdentifier(string? value)
        => !string.IsNullOrWhiteSpace(value) && ReverseDnsRegex().IsMatch(value);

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
        var projectRoot = Path.GetFullPath(Path.GetDirectoryName(Path.GetFullPath(manifestPath)) ?? ".");
        var rootTrimmed = projectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var rootPrefix = rootTrimmed + Path.DirectorySeparatorChar;

        RequireSafeScalar(errors, manifestPath, "$.name", manifest.Name);

        if (!IsValidIdentifier(manifest.Identifier))
        {
            errors.Add(
                $"Invalid cails.json at '{manifestPath}': property '$.identifier' must be a valid reverse-DNS identifier (e.g., 'com.example.myapp').");
        }

        RequireSafeScalar(errors, manifestPath, "$.version", manifest.Version);

        if (manifest.Backend is null)
        {
            errors.Add($"Invalid cails.json at '{manifestPath}': required object property '$.backend' is missing.");
        }
        else
        {
            RequireNonEmpty(errors, manifestPath, "$.backend.project", manifest.Backend.Project);
            if (!string.IsNullOrWhiteSpace(manifest.Backend.Project))
            {
                if (!manifest.Backend.Project.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add(
                        $"Invalid cails.json at '{manifestPath}': property '$.backend.project' must reference a '.csproj' file.");
                }

                ValidateContainedPath(
                    errors, manifestPath, "$.backend.project", manifest.Backend.Project,
                    rootTrimmed, rootPrefix, allowProjectRoot: false);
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

            var fullFrontendDir = ValidateContainedPath(
                errors, manifestPath, "$.frontend.dir", manifest.Frontend.Dir,
                rootTrimmed, rootPrefix, allowProjectRoot: true);
            ValidateContainedPath(
                errors, manifestPath, "$.frontend.distDir", manifest.Frontend.DistDir,
                rootTrimmed, rootPrefix, allowProjectRoot: false);
            var fullBindingsDir = ValidateContainedPath(
                errors, manifestPath, "$.frontend.bindingsOutDir", manifest.Frontend.BindingsOutDir,
                rootTrimmed, rootPrefix, allowProjectRoot: false);

            if (fullFrontendDir is not null
                && fullBindingsDir is not null
                && string.Equals(fullFrontendDir, fullBindingsDir, StringComparison.Ordinal))
            {
                errors.Add(
                    $"Invalid cails.json at '{manifestPath}': property '$.frontend.bindingsOutDir' must be a dedicated subdirectory and cannot equal '$.frontend.dir'.");
            }

            if (string.IsNullOrWhiteSpace(manifest.Frontend.PackageManager)
                || !SupportedPackageManagers.Contains(manifest.Frontend.PackageManager))
            {
                errors.Add(
                    $"Invalid cails.json at '{manifestPath}': property '$.frontend.packageManager' must be one of: npm, pnpm, bun, yarn.");
            }
        }

        return new ManifestValidationResult(manifestPath, errors.Count == 0 ? manifest : null, errors);
    }

    private static string? ValidateContainedPath(
        List<string> errors,
        string manifestPath,
        string jsonPath,
        string? raw,
        string rootTrimmed,
        string rootPrefix,
        bool allowProjectRoot)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        if (Path.IsPathRooted(raw) || raw.Contains(':', StringComparison.Ordinal))
        {
            errors.Add(
                $"Invalid cails.json at '{manifestPath}': property '{jsonPath}' must be a relative path inside the project root (got '{raw}').");
            return null;
        }

        var normalized = raw.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        var full = Path.GetFullPath(Path.Combine(rootTrimmed, normalized))
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        var isRoot = string.Equals(full, rootTrimmed, StringComparison.Ordinal);
        var isInside = full.StartsWith(rootPrefix, StringComparison.Ordinal);
        if (isInside || (allowProjectRoot && isRoot))
        {
            return full;
        }

        errors.Add(
            $"Invalid cails.json at '{manifestPath}': property '{jsonPath}' resolves outside the permitted project boundary (got '{raw}').");
        return null;
    }

    private static void RequireSafeScalar(List<string> errors, string manifestPath, string jsonPath, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add($"Invalid cails.json at '{manifestPath}': required property '{jsonPath}' must be a non-empty string.");
            return;
        }

        if (value.Contains('/', StringComparison.Ordinal)
            || value.Contains('\\', StringComparison.Ordinal)
            || value.Contains(':', StringComparison.Ordinal)
            || value.Contains("..", StringComparison.Ordinal)
            || value.IndexOfAny(['\r', '\n', '\0']) >= 0)
        {
            errors.Add($"Invalid cails.json at '{manifestPath}': property '{jsonPath}' contains forbidden path or control characters.");
        }
    }

    private static void RequireNonEmpty(List<string> errors, string manifestPath, string jsonPath, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors.Add($"Invalid cails.json at '{manifestPath}': required property '{jsonPath}' must be a non-empty string.");
        }
    }
}
