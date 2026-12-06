using System.Text.Json.Serialization;
using Cails.Core.Desktop.Types;
using Cails.Platform.Abstractions.Dialogs.Types;
using Cails.Platform.Abstractions.Screens.Types;
using Cails.Platform.Abstractions.Windowing.Types;

namespace Cails.Core.Desktop.Serialization;

/// <summary>
/// Source-generated AOT JSON context for built-in Cails desktop runtime RPC and event payloads.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(FileDropWirePayload))]
[JsonSerializable(typeof(ThemeWirePayload))]
[JsonSerializable(typeof(WindowBounds))]
[JsonSerializable(typeof(ScreenInfo))]
[JsonSerializable(typeof(IReadOnlyList<ScreenInfo>))]
[JsonSerializable(typeof(IReadOnlyList<string>))]
[JsonSerializable(typeof(OpenFileDialogOptions))]
[JsonSerializable(typeof(SaveFileDialogOptions))]
[JsonSerializable(typeof(MessageDialogOptions))]
[JsonSerializable(typeof(FileDialogFilter))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(bool))]
public sealed partial class CailsDesktopJsonContext : JsonSerializerContext
{
}
