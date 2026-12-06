using Cails.Platform.Abstractions.Validation;

namespace Cails.Platform.Abstractions.Windowing.Types;

/// <summary>
/// Represents window position and size in logical device-independent pixels.
/// </summary>
/// <param name="X">The horizontal origin in logical pixels.</param>
/// <param name="Y">The vertical origin in logical pixels.</param>
/// <param name="Width">The window width in logical pixels. Must be greater than zero.</param>
/// <param name="Height">The window height in logical pixels. Must be greater than zero.</param>
public readonly record struct WindowBounds(int X, int Y, int Width, int Height)
{
    /// <summary>
    /// Validates that <see cref="Width"/> and <see cref="Height"/> are strictly positive.
    /// </summary>
    /// <returns>This validated <see cref="WindowBounds"/> instance.</returns>
    public WindowBounds Validate()
    {
        Guard.ThrowIfNonPositive(Width, "Window width must be greater than zero.");
        Guard.ThrowIfNonPositive(Height, "Window height must be greater than zero.");
        return this;
    }
}
