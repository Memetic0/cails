using Cails.Core.Mediator.Types;

namespace Cails.Core.Desktop.Types;

/// <summary>
/// Mediator notification payload broadcast over the bridge when OS files are dropped onto a window (<c>cails:file-drop</c>).
/// </summary>
public sealed record FileDropWirePayload(IReadOnlyList<string> Paths, double X, double Y) : INotification;
