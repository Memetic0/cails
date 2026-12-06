namespace Cails.Platform.Abstractions.Hosting.Types;

/// <summary>
/// Cancellable event payload raised immediately prior to platform shutdown.
/// </summary>
public sealed class BeforeQuitEventArgs : EventArgs
{
    /// <summary>
    /// Gets or sets a value indicating whether the shutdown request should be cancelled.
    /// </summary>
    public bool Cancel { get; set; }
}
