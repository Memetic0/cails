using Cails.Core.Bridge.Protobuf;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.Exceptions;
using Cails.Core.Security.Types;

namespace Cails.Core.Bridge.Errors;

/// <summary>
/// Default <see cref="IBridgeExceptionMapper"/> translating <see cref="CailsException"/>,
/// <see cref="OperationCanceledException"/>, and unhandled exceptions into canonical gRPC trailers
/// with Release stack redaction and binary Protobuf detail encoding.
/// </summary>
public sealed class BridgeExceptionMapper : IBridgeExceptionMapper
{
    private readonly CailsSecurityOptions _securityOptions;
    private readonly IReadOnlyList<IProtoDetailsCodec> _detailsCodecs;

    /// <summary>Initializes a new instance of the <see cref="BridgeExceptionMapper"/> class.</summary>
    /// <param name="securityOptions">Security options controlling exception stack trace redaction.</param>
    /// <param name="detailsCodecs">Optional source-generated Protobuf detail encoders.</param>
    public BridgeExceptionMapper(
        CailsSecurityOptions? securityOptions = null,
        IEnumerable<IProtoDetailsCodec>? detailsCodecs = null)
    {
        _securityOptions = securityOptions ?? new CailsSecurityOptions();
        _detailsCodecs = detailsCodecs is not null ? [.. detailsCodecs] : [];
    }

    /// <inheritdoc />
    public GrpcErrorPayload Map(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is OperationCanceledException)
        {
            return new GrpcErrorPayload(
                Status: GrpcStatusCode.Cancelled,
                Code: "CANCELLED",
                Message: "The operation was cancelled.",
                Type: nameof(OperationCanceledException));
        }

        var includeStack = _securityOptions.IncludeExceptionDetails || _securityOptions.IsDevelopment;

        if (exception is CailsException cailsEx)
        {
            var status = string.Equals(cailsEx.Code, "INVALID_ARGS", StringComparison.Ordinal)
                ? GrpcStatusCode.InvalidArgument
                : GrpcStatusCode.FailedPrecondition;

            return new GrpcErrorPayload(
                Status: status,
                Code: cailsEx.Code,
                Message: cailsEx.Message,
                Type: cailsEx.GetType().Name,
                DetailsProto: EncodeDetails(cailsEx.Details),
                Stack: includeStack ? cailsEx.StackTrace : null);
        }

        var mappedStatus = exception switch
        {
            ArgumentException => GrpcStatusCode.InvalidArgument,
            KeyNotFoundException => GrpcStatusCode.NotFound,
            UnauthorizedAccessException => GrpcStatusCode.PermissionDenied,
            NotImplementedException => GrpcStatusCode.Unimplemented,
            TimeoutException => GrpcStatusCode.DeadlineExceeded,
            _ => GrpcStatusCode.Internal,
        };

        if (includeStack)
        {
            return new GrpcErrorPayload(
                Status: mappedStatus,
                Code: "INTERNAL_ERROR",
                Message: exception.Message,
                Type: exception.GetType().Name,
                Stack: exception.StackTrace);
        }

        return new GrpcErrorPayload(
            Status: mappedStatus,
            Code: "INTERNAL_ERROR",
            Message: "An unexpected internal error occurred.",
            Type: "InternalError",
            Stack: null);
    }

    private ReadOnlyMemory<byte> EncodeDetails(object? details)
    {
        if (details is null)
        {
            return ReadOnlyMemory<byte>.Empty;
        }

        if (details is byte[] rawBytes)
        {
            return rawBytes;
        }

        if (details is ReadOnlyMemory<byte> mem)
        {
            return mem;
        }

        foreach (var codec in _detailsCodecs)
        {
            if (codec.TryEncodeDetails(details, out var encoded))
            {
                return encoded;
            }
        }

        var w = new ProtoWriter(64);
        w.WriteStringField(1, details.ToString() ?? string.Empty);
        return w.WrittenMemory;
    }
}
