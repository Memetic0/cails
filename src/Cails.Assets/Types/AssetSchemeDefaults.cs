namespace Cails.Assets.Types;

/// <summary>
/// Shared constants describing the default custom URI scheme used by the Cails asset pipeline.
/// </summary>
public static class AssetSchemeDefaults
{
    /// <summary>
    /// Gets the default custom URI scheme name (<c>cails</c>).
    /// </summary>
    public const string DefaultScheme = "cails";

    /// <summary>
    /// Gets the default virtual host authority for custom scheme asset resolution.
    /// </summary>
    public const string DefaultHost = "app";
}
