namespace Cails.Platform.Abstractions.Menus.Types;

/// <summary>
/// Modifier key bitmask parsed from a cross-platform keyboard accelerator string.
/// </summary>
[Flags]
public enum AcceleratorModifiers
{
    /// <summary>No modifier keys.</summary>
    None = 0,
    /// <summary>Control key (<c>Ctrl</c>).</summary>
    Ctrl = 1,
    /// <summary>Shift key (<c>Shift</c>).</summary>
    Shift = 2,
    /// <summary>Alt / Option key (<c>Alt</c>).</summary>
    Alt = 4,
    /// <summary>Command (macOS) / Super / Meta key (<c>Cmd</c>).</summary>
    Meta = 8,
}
