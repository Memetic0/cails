using System.Text.Json.Serialization;

namespace Cails.Core.Desktop.Types;

/// <summary>
/// Wire payload emitted on the <c>cails:theme-changed</c> event channel when the OS dark/light theme changes.
/// </summary>
/// <param name="Theme">Lowercase theme name (<c>"dark"</c> or <c>"light"</c>).</param>
public sealed record ThemeWirePayload(
    [property: JsonPropertyName("theme")] string Theme);
