using System.Text.Json;
using Cails.Core.Events.Types;

namespace Cails.Core.Events;

/// <summary>
/// Symmetrical pub/sub event bus connecting C# services and all open desktop WebView windows.
/// </summary>
public interface IEventBus
{
    /// <summary>
    /// Broadcasts an event to all open windows and local C# subscribers.
    /// </summary>
    /// <param name="eventName">Event topic name.</param>
    /// <param name="data">JSON payload.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask EmitAsync(string eventName, JsonElement data, CancellationToken ct = default);

    /// <summary>
    /// Emits an event exclusively to a single target window by ID.
    /// </summary>
    /// <param name="windowId">Target window identifier.</param>
    /// <param name="eventName">Event topic name.</param>
    /// <param name="data">JSON payload.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask EmitToWindowAsync(string windowId, string eventName, JsonElement data, CancellationToken ct = default);

    /// <summary>
    /// Subscribes a C# callback to events matching <paramref name="eventName"/>.
    /// </summary>
    /// <param name="eventName">Event topic name.</param>
    /// <param name="handler">Callback invoked when the event fires.</param>
    /// <returns>An <see cref="IDisposable"/> handle that removes the subscription when disposed.</returns>
    IDisposable Subscribe(string eventName, Action<BridgeEventPayload> handler);

    /// <summary>
    /// Dispatches an event frame received from a JavaScript WebView to C# subscribers and optionally other windows.
    /// </summary>
    /// <param name="windowId">Originating window ID.</param>
    /// <param name="eventName">Event topic name.</param>
    /// <param name="data">JSON payload.</param>
    /// <param name="scope">Optional target scope.</param>
    /// <param name="ct">Cancellation token.</param>
    ValueTask DispatchFromJavaScriptAsync(
        string windowId,
        string eventName,
        JsonElement data,
        string? scope = null,
        CancellationToken ct = default);
}
