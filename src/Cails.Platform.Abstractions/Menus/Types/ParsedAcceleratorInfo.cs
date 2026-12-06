namespace Cails.Platform.Abstractions.Menus.Types;

/// <summary>
/// Immutable result of parsing a cross-platform keyboard accelerator (e.g., <c>CmdOrCtrl+S</c>)
/// for a specific target operating system.
/// </summary>
/// <param name="Modifiers">Resolved modifier key flags.</param>
/// <param name="Key">Normalized key name (e.g., <c>S</c>, <c>F11</c>, <c>Enter</c>).</param>
/// <param name="PlatformDisplayString">Human-readable OS shortcut string (e.g., <c>Cmd+S</c> or <c>Ctrl+S</c>).</param>
public sealed record ParsedAcceleratorInfo(
    AcceleratorModifiers Modifiers,
    string Key,
    string PlatformDisplayString);
