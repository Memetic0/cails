namespace Cails.Assets.Blobs.Types;

/// <summary>
/// Ticket returned when a binary buffer is registered in <see cref="IBlobStore"/>.
/// </summary>
/// <param name="Token">Cryptographic 128-bit random hex token.</param>
/// <param name="Path">Relative route path (e.g., <c>/__blob/&lt;token&gt;</c>).</param>
/// <param name="SizeBytes">Byte length of the stored buffer.</param>
/// <param name="ContentType">MIME content type.</param>
/// <param name="ExpiresAt">UTC timestamp after which the blob expires.</param>
public sealed record BlobTicketPayload(
    string Token,
    string Path,
    int SizeBytes,
    string ContentType,
    DateTimeOffset ExpiresAt);
