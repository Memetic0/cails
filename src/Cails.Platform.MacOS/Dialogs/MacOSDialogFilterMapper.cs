using Cails.Platform.Abstractions.Dialogs.Types;

namespace Cails.Platform.MacOS.Dialogs;

/// <summary>
/// Normalizes Cails file dialog extension filters for macOS <c>NSOpenPanel</c>/<c>NSSavePanel</c> Uniform Type filtering.
/// </summary>
public static class MacOSDialogFilterMapper
{
    /// <summary>Extracts normalized lowercase file extensions (without leading <c>*.</c>) from filters.</summary>
    public static IReadOnlyList<string> ExtractNormalizedExtensions(IReadOnlyList<FileDialogFilter>? filters)
    {
        if (filters is null || filters.Count == 0)
        {
            return [];
        }

        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var filter in filters)
        {
            foreach (var raw in filter.Extensions)
            {
                var trimmed = raw.Trim().TrimStart('*').TrimStart('.');
                if (trimmed.Length == 0 || trimmed == "*")
                {
                    return [];
                }

                if (seen.Add(trimmed))
                {
                    result.Add(trimmed.ToLowerInvariant());
                }
            }
        }

        return result;
    }

    /// <summary>Formats filters as a comma-separated extension string for the native Objective-C shim.</summary>
    public static string? ToExtensionsCsv(IReadOnlyList<FileDialogFilter>? filters)
    {
        var exts = ExtractNormalizedExtensions(filters);
        return exts.Count == 0 ? null : string.Join(',', exts);
    }
}
