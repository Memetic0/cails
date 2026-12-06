namespace Cails.Assets.Routing.Types;

/// <summary>
/// Normalized representation of an asset URI path with traversal and SPA-route flags.
/// </summary>
/// <param name="IsForbiddenTraversal">Whether the input contained path traversal segments or null bytes.</param>
/// <param name="Path">Normalized leading-slash asset path (e.g., <c>/index.html</c>).</param>
/// <param name="IsExtensionlessRoute">Whether the original path had no file extension and is eligible for SPA fallback.</param>
public readonly record struct NormalizedAssetPath(
    bool IsForbiddenTraversal,
    string Path,
    bool IsExtensionlessRoute);
