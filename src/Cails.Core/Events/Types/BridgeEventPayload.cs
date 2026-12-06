using System.Text.Json;

namespace Cails.Core.Events.Types;

/// <summary>
/// Payload delivered to C# subscribers when an event is emitted over <see cref="IEventBus"/> or from JavaScript.
/// </summary>
/// <param name="Name">Event topic name (e.g., <c>downloads:progress</c>).</param>
/// <param name="Data">JSON payload associated with the event.</param>
/// <param name="SourceWindowId">Originating window ID when emitted from JavaScript; <see langword="null"/> when emitted from C#.</param>
/// <param name="Scope">Optional target scope or window ID.</param>
public sealed record BridgeEventPayload(
    string Name,
    JsonElement Data,
    string? SourceWindowId = null,
    string? Scope = null);
