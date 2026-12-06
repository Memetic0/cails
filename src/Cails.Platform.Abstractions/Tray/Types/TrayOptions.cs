namespace Cails.Platform.Abstractions.Tray.Types;

/// <summary>
/// Configuration options for creating a native system tray / menu bar icon.
/// </summary>
/// <param name="Tooltip">Hover tooltip text.</param>
/// <param name="IconPng">Encoded PNG bytes for the tray icon.</param>
/// <param name="IsTemplateImage">On macOS, indicates whether the icon should auto-tint for light/dark menu bars.</param>
public sealed record TrayOptions(
    string Tooltip,
    ReadOnlyMemory<byte> IconPng,
    bool IsTemplateImage = false);
