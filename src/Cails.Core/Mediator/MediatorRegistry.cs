using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Cails.Core.Mediator.Types;
using Microsoft.Extensions.DependencyInjection;

namespace Cails.Core.Mediator;

/// <summary>
/// Thread-safe, zero-reflection <see cref="IMediatorRegistry"/> storing static generic dispatch delegates per concrete message type.
/// </summary>
public sealed class MediatorRegistry : IMediatorRegistry
{
    private readonly ConcurrentDictionary<Type, Func<IServiceProvider, object, CancellationToken, ValueTask<object?>>> _requests = new();
    private readonly ConcurrentDictionary<Type, Func<IServiceProvider, object, CancellationToken, IAsyncEnumerable<object?>>> _streams = new();
    private readonly ConcurrentDictionary<Type, INotificationProtoCodec> _codecsByType = new();
    private readonly ConcurrentDictionary<string, INotificationProtoCodec> _codecsByTopic = new(StringComparer.Ordinal);

    /// <summary>Initializes a new <see cref="MediatorRegistry"/> and applies all DI-registered registrars and codecs.</summary>
    public MediatorRegistry(
        IEnumerable<IMediatorRegistrar>? registrars = null,
        IEnumerable<INotificationProtoCodec>? codecs = null)
    {
        if (codecs is not null)
        {
            foreach (var codec in codecs) { RegisterNotificationCodec(codec); }
        }

        if (registrars is not null)
        {
            foreach (var registrar in registrars) { registrar.Register(this); }
        }
    }

    /// <inheritdoc />
    public void RegisterRequest<TRequest, TResponse>()
        where TRequest : IRequest<TResponse>
    {
        _requests[typeof(TRequest)] = static async (sp, reqObj, ct) =>
        {
            var result = await ExecutePipelineAsync<TRequest, TResponse>(sp, (TRequest)reqObj, ct).ConfigureAwait(false);
            return result;
        };
    }

    /// <inheritdoc />
    public void RegisterStream<TRequest, TItem>()
        where TRequest : IStreamRequest<TItem>
    {
        _streams[typeof(TRequest)] = static (sp, reqObj, ct) => BoxStreamAsync<TRequest, TItem>(sp, (TRequest)reqObj, ct);
    }

    /// <inheritdoc />
    public void RegisterNotification<TNotification>()
        where TNotification : INotification
    {
        // Typed PublishAsync<TNotification> resolves INotificationHandler<TNotification> directly without reflection.
    }

    /// <inheritdoc />
    public void RegisterNotificationCodec(INotificationProtoCodec codec)
    {
        ArgumentNullException.ThrowIfNull(codec);
        _codecsByType[codec.NotificationType] = codec;
        _codecsByTopic[codec.Topic] = codec;
    }

    /// <inheritdoc />
    public bool TryGetRequestDispatcher(Type requestType, out Func<IServiceProvider, object, CancellationToken, ValueTask<object?>>? dispatcher)
        => _requests.TryGetValue(requestType, out dispatcher);

    /// <inheritdoc />
    public bool TryGetStreamDispatcher(Type requestType, out Func<IServiceProvider, object, CancellationToken, IAsyncEnumerable<object?>>? dispatcher)
        => _streams.TryGetValue(requestType, out dispatcher);

    /// <inheritdoc />
    public bool TryGetCodecByType(Type notificationType, out INotificationProtoCodec? codec)
        => _codecsByType.TryGetValue(notificationType, out codec);

    /// <inheritdoc />
    public bool TryGetCodecByTopic(string topic, out INotificationProtoCodec? codec)
        => _codecsByTopic.TryGetValue(topic, out codec);

    internal static ValueTask<TResponse> ExecutePipelineAsync<TRequest, TResponse>(
        IServiceProvider scopedServices,
        TRequest request,
        CancellationToken ct)
        where TRequest : IRequest<TResponse>
    {
        var handler = scopedServices.GetRequiredService<IRequestHandler<TRequest, TResponse>>();
        RequestHandlerContinuation<TResponse> pipeline = token => handler.HandleAsync(request, token);

        var behaviors = scopedServices.GetServices<IPipelineBehavior<TRequest, TResponse>>().ToArray();
        for (var i = behaviors.Length - 1; i >= 0; i--)
        {
            var behavior = behaviors[i];
            var next = pipeline;
            pipeline = token => behavior.HandleAsync(request, next, token);
        }

        return pipeline(ct);
    }

    private static async IAsyncEnumerable<object?> BoxStreamAsync<TRequest, TItem>(
        IServiceProvider rootServices,
        TRequest request,
        [EnumeratorCancellation] CancellationToken ct)
        where TRequest : IStreamRequest<TItem>
    {
        await using var scope = rootServices.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<IStreamRequestHandler<TRequest, TItem>>();
        await foreach (var item in handler.HandleStreamAsync(request, ct).WithCancellation(ct).ConfigureAwait(false))
        {
            yield return item;
        }
    }
}
