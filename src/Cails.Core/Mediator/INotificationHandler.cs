using Cails.Core.Mediator.Types;

namespace Cails.Core.Mediator;

/// <summary>
/// Handles a broadcast <typeparamref name="TNotification"/> published through <see cref="IMediator"/>.
/// Multiple handlers may be registered for the same notification type.
/// </summary>
public interface INotificationHandler<in TNotification>
    where TNotification : INotification
{
    /// <summary>Handles the published notification asynchronously.</summary>
    ValueTask HandleAsync(TNotification notification, CancellationToken ct = default);
}
