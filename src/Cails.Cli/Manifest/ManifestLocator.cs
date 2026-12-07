using System.Text.Json;
using Cails.Cli.Manifest.Serialization;

namespace Cails.Cli.Manifest;

/// <summary>
/// Discovers, reads, deserializes, and validates <c>cails.json</c> from an explicit <c>--project</c> path
/// or by walking upward from the current working directory.
/// </summary>
public static class ManifestLocator
{
    /// <summary>Canonical project manifest filename.</summary>
    public const string ManifestFileName = "cails.json";

    /// <summary>Locates and loads <c>cails.json</c> from <paramref name="projectPathOrDir"/> or <paramref name="workingDirectory"/>.</summary>
    public static ManifestValidationResult Load(string workingDirectory, string? projectPathOrDir = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);

        string? resolvedPath;
        if (!string.IsNullOrWhiteSpace(projectPathOrDir))
        {
            var candidate = Path.IsPathRooted(projectPathOrDir)
                ? Path.GetFullPath(projectPathOrDir)
                : Path.GetFullPath(Path.Combine(workingDirectory, projectPathOrDir));

            if (File.Exists(candidate))
            {
                resolvedPath = candidate;
            }
            else if (Directory.Exists(candidate))
            {
                var inDir = Path.Combine(candidate, ManifestFileName);
                resolvedPath = File.Exists(inDir) ? inDir : FindUpwards(candidate);
            }
            else
            {
                return new ManifestValidationResult(
                    candidate,
                    null,
                    [$"Could not find 'cails.json' at specified --project path '{candidate}'."]);
            }

            if (resolvedPath is null)
            {
                return new ManifestValidationResult(
                    candidate,
                    null,
                    [$"Could not find '{ManifestFileName}' in '{candidate}' or any parent directory."]);
            }
        }
        else
        {
            resolvedPath = FindUpwards(Path.GetFullPath(workingDirectory));
            if (resolvedPath is null)
            {
                var fallbackPath = Path.Combine(Path.GetFullPath(workingDirectory), ManifestFileName);
                return new ManifestValidationResult(
                    fallbackPath,
                    null,
                    [$"Could not find '{ManifestFileName}' in '{Path.GetFullPath(workingDirectory)}' or any parent directory. Run 'cails init' or pass '--project <path>'."]);
            }
        }

        return LoadFromFile(resolvedPath);
    }

    /// <summary>Deserializes and validates the <c>cails.json</c> file at <paramref name="manifestPath"/>.</summary>
    public static ManifestValidationResult LoadFromFile(string manifestPath)
    {
        var fullPath = Path.GetFullPath(manifestPath);
        if (!File.Exists(fullPath))
        {
            return new ManifestValidationResult(fullPath, null, [$"Manifest file not found: '{fullPath}'."]);
        }

        try
        {
            var json = File.ReadAllText(fullPath);
            var parsed = JsonSerializer.Deserialize(json, CailsManifestJsonContext.Default.CailsProjectManifest);
            return ManifestValidator.Validate(fullPath, parsed);
        }
        catch (JsonException ex)
        {
            var lineInfo = ex.LineNumber is { } line
                ? $" (line {line + 1}, col {(ex.BytePositionInLine ?? 0) + 1})"
                : string.Empty;
            var pathPart = string.IsNullOrWhiteSpace(ex.Path) ? string.Empty : $" at '{ex.Path}'";
            return new ManifestValidationResult(
                fullPath,
                null,
                [$"Invalid cails.json at '{fullPath}'{lineInfo}{pathPart}: {ex.Message}"]);
        }
        catch (IOException ex)
        {
            return new ManifestValidationResult(
                fullPath,
                null,
                [$"Unable to read cails.json at '{fullPath}': {ex.Message}"]);
        }
    }

    private static string? FindUpwards(string startDir)
    {
        var current = new DirectoryInfo(startDir);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, ManifestFileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        return null;
    }
}
