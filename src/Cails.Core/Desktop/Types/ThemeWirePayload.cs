using Cails.Core.Mediator.Types;

namespace Cails.Core.Desktop.Types;

/// <summary>
/// Mediator notification payload broadcast over the bridge when the OS light/dark theme changes (<c>cails:theme-changed</c>).
/// </summary>
public sealed record ThemeWirePayload(string Theme) : INotification;
