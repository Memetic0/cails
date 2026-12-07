namespace Cails.Sdk.Assets.Types;

/// <summary>
/// Cached build metadata for a single compile-time embedded static asset.
/// </summary>
public sealed record AssetStampInfo(
    string Route,
    long Length,
    long LastWriteUtcTicks,
    string Sha256Hex,
    string ContentType,
    bool IsBrotliCompressed,
    string ResourceName,
    string StagedFilePath);
