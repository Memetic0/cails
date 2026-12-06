using Cails.Assets.Pipeline.Types;

namespace Cails.Assets.Pipeline;

/// <summary>
/// In-memory asset serving pipeline handling custom-scheme WebView requests with zero network sockets.
/// </summary>
public interface IAssetPipeline
{
    /// <summary>
    /// Processes an in-memory <see cref="AssetRequest"/> and returns the corresponding <see cref="AssetResponse"/>.
    /// </summary>
    /// <param name="request">Incoming asset request.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask<AssetResponse> HandleAsync(AssetRequest request, CancellationToken ct = default);
}
