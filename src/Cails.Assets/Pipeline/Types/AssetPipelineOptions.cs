namespace Cails.Assets.Pipeline.Types;

/// <summary>
/// Configuration options for <see cref="AssetPipeline"/> routing, SPA fallback, and CSP headers.
/// </summary>
public sealed class AssetPipelineOptions
{
    /// <summary>Gets the default strict Production Content-Security-Policy header.</summary>
    public const string DefaultProductionCsp =
        "default-src 'self' cails: https://cails.localhost; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob: cails: https://cails.localhost; connect-src 'self' cails: https://cails.localhost; object-src 'none'; base-uri 'self'";

    /// <summary>Gets the relaxed Development Content-Security-Policy header supporting Vite HMR.</summary>
    public const string DefaultDevelopmentCsp =
        "default-src 'self' 'unsafe-inline' 'unsafe-eval' http://localhost:* ws://localhost:* cails: https://cails.localhost; object-src 'none'";

    /// <summary>Gets or sets the default index document name.</summary>
    public string DefaultDocument { get; set; } = "index.html";

    /// <summary>Gets or sets the SPA fallback document path.</summary>
    public string SpaFallbackDocument { get; set; } = "/index.html";

    /// <summary>Gets or sets a value indicating whether extensionless routes fall back to <see cref="SpaFallbackDocument"/>.</summary>
    public bool EnableSpaFallback { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the pipeline is running in development mode.</summary>
    public bool IsDevelopment { get; set; }

    /// <summary>Gets or sets an optional explicit CSP header overriding the default Production/Development policy.</summary>
    public string? ContentSecurityPolicy { get; set; }

    /// <summary>Gets or sets the maximum permitted decompressed byte size for Brotli-compressed assets.</summary>
    public int MaxDecompressedAssetBytes { get; set; } = Cails.Assets.Http.BrotliAssetDecoder.DefaultMaxDecompressedBytes;

    /// <summary>Returns the effective Content-Security-Policy value for HTML responses.</summary>
    public string GetEffectiveContentSecurityPolicy()
        => !string.IsNullOrWhiteSpace(ContentSecurityPolicy)
            ? ContentSecurityPolicy
            : IsDevelopment
                ? DefaultDevelopmentCsp
                : DefaultProductionCsp;
}
