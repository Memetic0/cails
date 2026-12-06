using System.Text;

namespace Cails.Sdk.Bindings;

/// <summary>
/// Atomic, deterministic write-if-changed emitter for generated TypeScript binding files.
/// Normalizes line endings to LF, preserves exact file mtimes when content is unchanged (preventing
/// spurious Vite HMR reloads), and optionally prunes orphaned <c>.ts</c> files.
/// </summary>
public static class TypeScriptAtomicWriter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Synchronizes <paramref name="files"/> into <paramref name="outputDirectory"/> atomically.
    /// </summary>
    /// <param name="outputDirectory">Destination bindings directory.</param>
    /// <param name="files">Map of relative filename (e.g., <c>models.ts</c>) to generated content.</param>
    /// <param name="pruneOrphans">When <see langword="true"/>, removes stale <c>.ts</c> files not present in <paramref name="files"/>.</param>
    /// <returns>The total number of files written or deleted.</returns>
    public static int WriteAll(
        string outputDirectory,
        IReadOnlyDictionary<string, string> files,
        bool pruneOrphans = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputDirectory);
        ArgumentNullException.ThrowIfNull(files);

        Directory.CreateDirectory(outputDirectory);
        var changes = 0;
        var expectedFullPaths = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in files.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            var sanitizedRel = entry.Key.Replace('\\', '/').TrimStart('/');
            if (sanitizedRel.Contains("..", StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Unsafe relative path in generated bindings: '{entry.Key}'.");
            }

            var targetPath = Path.GetFullPath(Path.Combine(outputDirectory, sanitizedRel));
            expectedFullPaths.Add(targetPath);

            var parentDir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            var normalized = NormalizeLf(entry.Value);
            var desiredBytes = Utf8NoBom.GetBytes(normalized);

            if (File.Exists(targetPath))
            {
                var existingBytes = File.ReadAllBytes(targetPath);
                if (existingBytes.AsSpan().SequenceEqual(desiredBytes))
                {
                    continue;
                }
            }

            var tempPath = targetPath + ".tmp." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllBytes(tempPath, desiredBytes);
                File.Move(tempPath, targetPath, overwrite: true);
                changes++;
            }
            catch
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }

                throw;
            }
        }

        if (pruneOrphans)
        {
            foreach (var existing in Directory.EnumerateFiles(outputDirectory, "*.*", SearchOption.AllDirectories))
            {
                if (!existing.EndsWith(".ts", StringComparison.OrdinalIgnoreCase)
                    && !existing.EndsWith(".proto", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var full = Path.GetFullPath(existing);
                if (!expectedFullPaths.Contains(full))
                {
                    File.Delete(full);
                    changes++;
                }
            }
        }

        return changes;
    }

    private static string NormalizeLf(string content)
    {
        var lf = content.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        return lf.EndsWith('\n') ? lf : lf + "\n";
    }
}
