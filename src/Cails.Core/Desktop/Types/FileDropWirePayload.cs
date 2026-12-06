using System.Text.Json.Serialization;

namespace Cails.Core.Desktop.Types;

/// <summary>
/// Wire payload emitted on the <c>cails:file-drop</c> event channel when OS files are dropped onto a window.
/// </summary>
/// <param name="Paths">Verified local filesystem paths.</param>
/// <param name="X">Horizontal window drop coordinate.</param>
/// <param name="Y">Vertical window drop coordinate.</param>
public sealed record FileDropWirePayload(
    [property: JsonPropertyName("paths")] IReadOnlyList<string> Paths,
    [property: JsonPropertyName("x")] double X,
    [property: JsonPropertyName("y")] double Y);
