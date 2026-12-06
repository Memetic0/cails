namespace Cails.Assets.Blobs.Types;

internal sealed record StoredBlobEntry(
    ReadOnlyMemory<byte> Data,
    string ContentType,
    bool ConsumeOnce,
    DateTimeOffset ExpiresAt);
