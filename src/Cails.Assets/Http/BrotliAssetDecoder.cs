using System.IO.Compression;
using System.Security.Cryptography;

namespace Cails.Assets.Http;

/// <summary>
/// Provides Brotli decompression and deterministic SHA-256 HTTP ETag generation for static assets.
/// </summary>
public static class BrotliAssetDecoder
{
    /// <summary>
    /// Decompresses a Brotli-encoded buffer into raw bytes.
    /// </summary>
    /// <param name="compressed">Brotli-compressed input bytes.</param>
    /// <returns>The decompressed raw bytes.</returns>
    public static byte[] Decompress(ReadOnlyMemory<byte> compressed)
    {
        using var input = new MemoryStream(compressed.ToArray(), writable: false);
        using var brotli = new BrotliStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        brotli.CopyTo(output);
        return output.ToArray();
    }

    /// <summary>
    /// Compresses raw bytes using Brotli with optimal compression.
    /// </summary>
    /// <param name="raw">Uncompressed input bytes.</param>
    /// <returns>Brotli-compressed bytes.</returns>
    public static byte[] Compress(ReadOnlySpan<byte> raw)
    {
        using var output = new MemoryStream();
        using (var brotli = new BrotliStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            brotli.Write(raw);
        }

        return output.ToArray();
    }

    /// <summary>
    /// Computes a deterministic quoted strong HTTP ETag from SHA-256 content hash.
    /// </summary>
    /// <param name="bytes">Content bytes to hash.</param>
    /// <returns>A quoted ETag string such as <c>"a1b2c3d4e5f60718"</c>.</returns>
    public static string ComputeETag(ReadOnlySpan<byte> bytes)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(bytes, hash);
        return $"\"{Convert.ToHexString(hash[..8]).ToLowerInvariant()}\"";
    }
}
