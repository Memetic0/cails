using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using Cails.Core.Attributes;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Exceptions;
using Cails.Core.Mediator;
using Cails.Core.Mediator.Types;

namespace Cails.Generators.Tests.Fixtures;

public enum TaskPriority
{
    Low = 1,
    Normal = 2,
    High = 3,
}

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum LifecycleTag
{
    Draft,
    Active,
    Archived,
}

/// <summary>Structured validation error detail payload.</summary>
public sealed record FieldErrorDetails(string FieldName, int MinLength);

/// <summary>Thrown when a required name parameter is blank.</summary>
[CailsErrorCode("EMPTY_NAME")]
public sealed class EmptyNameException : CailsException
{
    public EmptyNameException(string fieldName, int minLength)
        : base("EMPTY_NAME", $"Field '{fieldName}' must be at least {minLength} characters.", new FieldErrorDetails(fieldName, minLength))
    {
        Details = new FieldErrorDetails(fieldName, minLength);
    }

    public new FieldErrorDetails Details { get; }
}

[CailsErrorCode("STREAM_BOOM")]
public sealed class StreamBoomException : CailsException
{
    public StreamBoomException(int failedAt)
        : base("STREAM_BOOM", $"Stream failed at index {failedAt}.", new FieldErrorDetails("index", failedAt))
    {
        Details = new FieldErrorDetails("index", failedAt);
    }

    public new FieldErrorDetails Details { get; }
}

/// <summary>Emitted during background job progress.</summary>
[CailsEvent("task:progress")]
public sealed record TaskProgressEvent(string JobId, int Percent) : INotification;

/// <summary>Sample Mediator query auto-wired by Roslyn without reflection.</summary>
public sealed record ComputeChecksumQuery(string Input) : IRequest<int>;

public sealed class ComputeChecksumHandler : IRequestHandler<ComputeChecksumQuery, int>
{
    public ValueTask<int> HandleAsync(ComputeChecksumQuery request, CancellationToken ct = default)
        => ValueTask.FromResult(request.Input.Sum(static ch => (int)ch));
}

public sealed class TaskProgressTracker
{
    public List<TaskProgressEvent> Received { get; } = [];
}

public sealed class TaskProgressNotificationHandler(TaskProgressTracker tracker) : INotificationHandler<TaskProgressEvent>
{
    public ValueTask HandleAsync(TaskProgressEvent notification, CancellationToken ct = default)
    {
        lock (tracker.Received) { tracker.Received.Add(notification); }
        return ValueTask.CompletedTask;
    }
}

public sealed record ItemDto(string Id, string Label, TaskPriority Priority, LifecycleTag Tag);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount);

public sealed record TreeNodeDto(string Name, IReadOnlyList<TreeNodeDto> Children, TreeNodeDto? Parent = null);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(CircleGeo), "circle")]
[JsonDerivedType(typeof(RectGeo), "rect")]
public abstract record GeoShape;
public sealed record CircleGeo(double Radius) : GeoShape;
public sealed record RectGeo(double Width, double Height) : GeoShape;

public sealed class InitRequiredBinaryDto
{
    public required string RequiredName { get; init; }
    public string OptionalInit { get; init; } = string.Empty;
    public required byte[] RawBytes { get; init; }
    public ReadOnlyMemory<byte> SliceBytes { get; init; }
    [CailsInt64AsString]
    public ulong UnsignedId { get; init; }
}

public sealed record ScalarBundle(
    bool Flag,
    string Text,
    char Letter,
    byte SmallByte,
    short SmallShort,
    int WholeInt,
    long SafeLong,
    double FloatVal,
    decimal Money,
    int? MaybeInt,
    string? MaybeText,
    DateTimeOffset Timestamp,
    DateOnly CalendarDate,
    Guid CorrelationId);

/// <summary>Comprehensive round-trip fixture covering 25+ type and method shapes.</summary>
[CailsService]
public sealed class RoundTripService
{
    private int _invocations;

    public ScalarBundle EchoScalars(ScalarBundle input) { _invocations++; return input; }

    [return: CailsInt64AsString]
    public long EchoBigInt([CailsInt64AsString] long bigId) { _invocations++; return bigId + 1; }

    [return: CailsInt64AsString]
    public ulong EchoBigUInt([CailsInt64AsString] ulong bigId) { _invocations++; return bigId; }

    public Int128 EchoInt128(Int128 value) { _invocations++; return value; }

    public UInt128 EchoUInt128(UInt128 value) { _invocations++; return value; }

    public InitRequiredBinaryDto EchoInitRequiredDto(InitRequiredBinaryDto input) { _invocations++; return input; }

    public Task<int?> EchoNullableIntAsync(int? value) { _invocations++; return Task.FromResult(value); }

    public async IAsyncEnumerable<int?> StreamNullableIntsAsync([EnumeratorCancellation] CancellationToken ct = default)
    {
        _invocations++;
        int?[] vals = [10, null, 30];
        foreach (var v in vals)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Yield();
            yield return v;
        }
    }

    public byte[] ReverseBytes(byte[] data)
    {
        _invocations++;
        var copy = (byte[])data.Clone();
        Array.Reverse(copy);
        return copy;
    }

    public ReadOnlyMemory<byte> EchoReadOnlyMemory(ReadOnlyMemory<byte> data) { _invocations++; return data; }

    public IReadOnlyList<string> EchoList(IReadOnlyList<string> items) { _invocations++; return items; }

    public Dictionary<string, int> EchoMap(Dictionary<string, int> scores) { _invocations++; return scores; }

    public Task<PagedResult<ItemDto>> QueryItemsAsync(TaskPriority priority, LifecycleTag tag, CancellationToken ct)
    {
        _invocations++;
        ct.ThrowIfCancellationRequested();
        var item = new ItemDto("item-1", "Alpha", priority, tag);
        return Task.FromResult(new PagedResult<ItemDto>([item], 1));
    }

    public TreeNodeDto EchoTree(TreeNodeDto node) { _invocations++; return node; }

    public ValueTask<GeoShape> EchoShapeAsync(GeoShape shape) { _invocations++; return ValueTask.FromResult(shape); }

    /// <summary>Tests compile-time default parameter values and CallContext injection.</summary>
    public string FormatWithDefaults(
        CallContext context,
        string prefix = "DEFAULT_PREFIX",
        int count = 7,
        bool shout = true,
        TaskPriority priority = TaskPriority.High)
    {
        _invocations++;
        var msg = $"{context.WindowId}:{prefix}:{count}:{priority}";
        return shout ? msg.ToUpperInvariant() : msg;
    }

    public void VoidNoOp() => _invocations++;

    public Task TaskNoOpAsync(CancellationToken ct) { _invocations++; return Task.CompletedTask; }

    public ValueTask<string> GreetOrThrowAsync(string name, CancellationToken ct)
    {
        _invocations++;
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new EmptyNameException("name", 1);
        }

        return ValueTask.FromResult($"Hello, {name}!");
    }

    public async IAsyncEnumerable<int> StreamNumbersAsync(
        int count,
        bool failHalfway = false,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        _invocations++;
        for (var i = 0; i < count; i++)
        {
            ct.ThrowIfCancellationRequested();
            if (failHalfway && i == count / 2)
            {
                throw new StreamBoomException(i);
            }

            await Task.Yield();
            yield return i * 10;
        }
    }
}
