namespace Cails.Core.Mediator.Types;

/// <summary>
/// Marker interface for a streaming Mediator request yielding an asynchronous sequence of <typeparamref name="TItem"/>.
/// </summary>
/// <typeparam name="TItem">Element type yielded by the matching stream handler.</typeparam>
public interface IStreamRequest<out TItem>;
