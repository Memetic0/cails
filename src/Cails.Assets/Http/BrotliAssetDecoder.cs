using System.Buffers;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace Cails.Assets.Http;

/// <summary>
/// Provides bounded Brotli decompression and deterministic SHA-256 HTTP ETag generation for static assets.
/// </summary>
public static class BrotliAssetDecoder
{
    /// <summary>Default maximum decompressed asset size (64 MiB) guarding against decompression bombs.</summary>
    public const int DefaultMaxDecompressedBytes = 64 * 1024 * 1024;

    /// <summary>
    /// Decompresses a Brotli-encoded buffer into raw bytes while enforcing <paramref name="maxDecompressedBytes"/>.
    /// </summary>
    /// <param name="compressed">Brotli-compressed input bytes.</param>
    /// <param name="maxDecompressedBytes">Maximum allowed decompressed payload size in bytes.</param>
    /// <returns>The decompressed raw bytes.</returns>
    public static byte[] Decompress(ReadOnlyMemory<byte> compressed, int maxDecompressedBytes = DefaultMaxDecompressedBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxDecompressedBytes);

        using var input = MemoryMarshal.TryGetArray(compressed, out var segment) && segment.Array is not null
            ? new MemoryStream(segment.Array, segment.Offset, segment.Count, writable: false)
            : new MemoryStream(compressed.ToArray(), writable: false);
        using var brotli = new BrotliStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();

        var buffer = ArrayPool<byte>.Shared.Rent(16 * 1024);
        try
        {
            long total = 0;
            int read;
            while ((read = brotli.Read(buffer, 0, buffer.Length)) > 0)
            {
                total += read;
                if (total > maxDecompressedBytes)
                {
                    throw new InvalidDataException($"Decompressed Brotli asset exceeded maximum permitted size of {maxDecompressedBytes} bytes.");
                }

                output.Write(buffer, 0, read);
            }

            return output.ToArray();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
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
