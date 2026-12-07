namespace Cails.Assets.Providers.Types;

/// <summary>
/// Compile-time metadata describing a single embedded static asset compiled into an application assembly.
/// </summary>
/// <param name="ResourceName">Logical manifest resource name passed to <see cref="System.Reflection.Assembly.GetManifestResourceStream(string)"/>.</param>
/// <param name="ContentType">Pre-resolved HTTP MIME Content-Type value.</param>
/// <param name="ETag">Strong SHA-256 ETag computed at build time.</param>
/// <param name="IsBrotliCompressed">Whether the embedded payload bytes are Brotli-compressed.</param>
/// <param name="ContentFactory">Optional NativeAOT-safe static RVA byte span loader bypassing manifest stream lookup.</param>
public sealed record EmbeddedAssetInfo(
    string ResourceName,
    string ContentType,
    string ETag,
    bool IsBrotliCompressed,
    Func<byte[]>? ContentFactory = null);
