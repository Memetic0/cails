namespace Cails.Platform.Abstractions.Windowing;

/// <summary>
/// Parses RFC 2483 <c>text/uri-list</c> payloads (e.g., from GTK/X11/Wayland file drops)
/// into decoded local filesystem paths.
/// </summary>
public static class FileDropUriParser
{
    /// <summary>
    /// Extracts local file paths from a newline-delimited <c>text/uri-list</c> string.
    /// </summary>
    /// <param name="uriListText">Raw URI list payload.</param>
    /// <returns>Ordered list of decoded local filesystem paths.</returns>
    public static IReadOnlyList<string> ParseUriList(string? uriListText)
    {
        if (string.IsNullOrWhiteSpace(uriListText))
        {
            return [];
        }

        var paths = new List<string>();
        var lines = uriListText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var line in lines)
        {
            if (line.StartsWith('#'))
            {
                continue;
            }

            if (Uri.TryCreate(line, UriKind.Absolute, out var uri) && uri.IsFile)
            {
                string rawPath;
                if (uri.IsUnc || !string.IsNullOrEmpty(uri.Host))
                {
                    if (!string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    rawPath = uri.AbsolutePath;
                }
                else
                {
                    rawPath = uri.LocalPath;
                }

                var localPath = Uri.UnescapeDataString(rawPath);
                if (!string.IsNullOrWhiteSpace(localPath)
                    && !localPath.StartsWith("//", StringComparison.Ordinal)
                    && !localPath.StartsWith("\\\\", StringComparison.Ordinal))
                {
                    paths.Add(localPath);
                }
            }
            else if ((line.StartsWith('/') && !line.StartsWith("//", StringComparison.Ordinal))
                || (line.Length > 2 && char.IsAsciiLetter(line[0]) && line[1] == ':'))
            {
                paths.Add(line);
            }
        }

        return paths;
    }
}
