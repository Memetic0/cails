using Cails.Assets.Http;
using Cails.Assets.Providers.Types;

namespace Cails.Assets.Providers;

/// <summary>
/// Disk-backed <see cref="IAssetProvider"/> strictly confined to a canonical root directory,
/// resolving symlinks and junctions so targets outside the root cannot be read.
/// </summary>
public sealed class PhysicalDirectoryAssetProvider : IAssetProvider
{
    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly string _rootFullPath;

    /// <summary>
    /// Initializes a new instance of the <see cref="PhysicalDirectoryAssetProvider"/> class.
    /// </summary>
    /// <param name="rootDirectory">Root directory containing static web assets.</param>
    public PhysicalDirectoryAssetProvider(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        var full = ResolveCanonicalDirectory(Path.GetFullPath(rootDirectory));
        _rootFullPath = full.EndsWith(Path.DirectorySeparatorChar) ? full : full + Path.DirectorySeparatorChar;
    }

    /// <inheritdoc />
    public async ValueTask<AssetEntry?> TryGetAsync(string normalizedPath, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(normalizedPath) || !normalizedPath.StartsWith('/'))
        {
            return null;
        }

        var relative = normalizedPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var candidate = Path.GetFullPath(Path.Combine(_rootFullPath, relative));
        if (!candidate.StartsWith(_rootFullPath, PathComparison) || !File.Exists(candidate))
        {
            return null;
        }

        var resolvedFile = ResolveCanonicalFileWithinRoot(candidate);
        if (resolvedFile is null || !File.Exists(resolvedFile))
        {
            return null;
        }

        var bytes = await File.ReadAllBytesAsync(resolvedFile, ct).ConfigureAwait(false);
        return new AssetEntry(bytes, ETag: BrotliAssetDecoder.ComputeETag(bytes));
    }

    private string? ResolveCanonicalFileWithinRoot(string candidatePath)
    {
        try
        {
            // Verify every intermediate directory between _rootFullPath and candidatePath stays inside root.
            var parentDir = Path.GetDirectoryName(candidatePath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                var canonicalParent = ResolveCanonicalDirectory(parentDir);
                var canonicalParentWithSep = canonicalParent.EndsWith(Path.DirectorySeparatorChar)
                    ? canonicalParent
                    : canonicalParent + Path.DirectorySeparatorChar;
                if (!canonicalParentWithSep.StartsWith(_rootFullPath, PathComparison))
                {
                    return null;
                }
            }

            var fileInfo = new FileInfo(candidatePath);
            var target = fileInfo.ResolveLinkTarget(returnFinalTarget: true);
            var finalPath = target is not null
                ? Path.GetFullPath(target.FullName)
                : Path.GetFullPath(candidatePath);

            var finalParent = Path.GetDirectoryName(finalPath);
            if (!string.IsNullOrEmpty(finalParent))
            {
                var canonicalFinalParent = ResolveCanonicalDirectory(finalParent);
                finalPath = Path.Combine(canonicalFinalParent, Path.GetFileName(finalPath));
            }

            return finalPath.StartsWith(_rootFullPath, PathComparison) ? finalPath : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string ResolveCanonicalDirectory(string directoryPath)
    {
        var full = Path.GetFullPath(directoryPath);
        if (!Directory.Exists(full))
        {
            return full;
        }

        var root = Path.GetPathRoot(full) ?? string.Empty;
        var current = root;
        var rest = full[root.Length..];
        var segments = rest.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

        foreach (var seg in segments)
        {
            var next = Path.Combine(current, seg);
            try
            {
                var info = new DirectoryInfo(next);
                var linkTarget = info.ResolveLinkTarget(returnFinalTarget: true);
                current = linkTarget is not null ? Path.GetFullPath(linkTarget.FullName) : next;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                current = next;
            }
        }

        return current;
    }
}
