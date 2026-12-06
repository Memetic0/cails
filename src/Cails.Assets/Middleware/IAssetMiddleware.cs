using Cails.Assets.Pipeline.Types;

namespace Cails.Assets.Middleware;

/// <summary>
/// Intercepts and optionally handles or decorates requests flowing through <see cref="Pipeline.IAssetPipeline"/>.
/// </summary>
public interface IAssetMiddleware
{
    /// <summary>
    /// Handles an incoming asset request or delegates to <paramref name="nextHandler"/>.
    /// </summary>
    /// <param name="request">Incoming asset request.</param>
    /// <param name="nextHandler">Next delegate in the asset middleware pipeline.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask<AssetResponse> InvokeAsync(
        AssetRequest request,
        Func<AssetRequest, CancellationToken, ValueTask<AssetResponse>> nextHandler,
        CancellationToken ct = default);
}
