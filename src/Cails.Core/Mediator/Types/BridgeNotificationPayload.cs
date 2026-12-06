namespace Cails.Core.Mediator.Types;

/// <summary>
/// Binary Protobuf notification envelope crossing between C# Mediator handlers and WebView windows.
/// </summary>
/// <param name="Topic">Notification topic identifier (e.g., <c>task:progress</c>, <c>cails:file-drop</c>).</param>
/// <param name="PayloadProto">Raw Protobuf-encoded notification payload bytes.</param>
/// <param name="SourceWindowId">Originating window ID when published from JavaScript, or <see langword="null"/> from C#.</param>
/// <param name="Scope">Optional routing scope (<c>*</c>, <c>backend</c>, or target window ID).</param>
public sealed record BridgeNotificationPayload(
    string Topic,
    ReadOnlyMemory<byte> PayloadProto,
    string? SourceWindowId = null,
    string? Scope = null);
