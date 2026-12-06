using System.Collections.Concurrent;
using System.Text.Json;
using Cails.Core.Bridge.Protocol;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.Events.Types;
using Cails.Core.Windowing;

namespace Cails.Core.Events;

/// <summary>
/// Thread-safe multi-window <see cref="IEventBus"/> delivering Wire Protocol v1 event frames in-memory.
/// </summary>
public sealed class EventBus : IEventBus
{
    private readonly IWindowManager _windowManager;
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<Guid, Action<BridgeEventPayload>>> _subscribers = new(StringComparer.Ordinal);

    /// <summary>
    /// Initializes a new instance of the <see cref="EventBus"/> class.
    /// </summary>
    /// <param name="windowManager">Window registry used to route outbound events to open WebViews.</param>
    public EventBus(IWindowManager windowManager)
    {
        _windowManager = windowManager ?? throw new ArgumentNullException(nameof(windowManager));
    }

    /// <inheritdoc />
    public async ValueTask EmitAsync(string eventName, JsonElement data, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);

        var cloned = data.Clone();
        NotifyLocalSubscribers(new BridgeEventPayload(eventName, cloned));

        var json = WireFrameCodec.Serialize(WireFramePayload.CreateEvent(eventName, cloned));
        foreach (var window in _windowManager.All)
        {
            await window.WebView.PostMessageJsonAsync(json, ct).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async ValueTask EmitToWindowAsync(string windowId, string eventName, JsonElement data, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(windowId);
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);

        if (_windowManager.TryGet(windowId, out var window) && window is not null)
        {
            var json = WireFrameCodec.Serialize(WireFramePayload.CreateEvent(eventName, data.Clone(), windowId));
            await window.WebView.PostMessageJsonAsync(json, ct).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public IDisposable Subscribe(string eventName, Action<BridgeEventPayload> handler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        ArgumentNullException.ThrowIfNull(handler);

        var id = Guid.NewGuid();
        var topic = _subscribers.GetOrAdd(eventName, static _ => new ConcurrentDictionary<Guid, Action<BridgeEventPayload>>());
        topic[id] = handler;

        return new EventSubscriptionHandle(() =>
        {
            if (_subscribers.TryGetValue(eventName, out var dict))
            {
                dict.TryRemove(id, out _);
            }
        });
    }

    /// <inheritdoc />
    public async ValueTask DispatchFromJavaScriptAsync(
        string windowId,
        string eventName,
        JsonElement data,
        string? scope = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(eventName);
        var cloned = data.Clone();
        NotifyLocalSubscribers(new BridgeEventPayload(eventName, cloned, windowId, scope));

        if (string.Equals(scope, "*", StringComparison.Ordinal))
        {
            var json = WireFrameCodec.Serialize(WireFramePayload.CreateEvent(eventName, cloned));
            foreach (var window in _windowManager.All)
            {
                await window.WebView.PostMessageJsonAsync(json, ct).ConfigureAwait(false);
            }

            return;
        }

        if (!string.IsNullOrWhiteSpace(scope) && !string.Equals(scope, "backend", StringComparison.OrdinalIgnoreCase))
        {
            await EmitToWindowAsync(scope, eventName, cloned, ct).ConfigureAwait(false);
        }
    }

    private void NotifyLocalSubscribers(BridgeEventPayload payload)
    {
        if (!_subscribers.TryGetValue(payload.Name, out var dict))
        {
            return;
        }

        foreach (var (_, handler) in dict)
        {
            handler(payload);
        }
    }
}
