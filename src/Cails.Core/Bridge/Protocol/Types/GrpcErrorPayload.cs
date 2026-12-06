namespace Cails.Core.Bridge.Protocol.Types;

/// <summary>
/// Structured gRPC trailer error payload carrying canonical status, domain code, and binary Protobuf details.
/// </summary>
/// <param name="Status">Canonical gRPC status code.</param>
/// <param name="Code">Application-defined or framework error code (e.g., <c>EMPTY_NAME</c>, <c>CANCELLED</c>).</param>
/// <param name="Message">Human-readable error description.</param>
/// <param name="Type">Optional exception type name.</param>
/// <param name="DetailsProto">Optional Protobuf-encoded structured error details.</param>
/// <param name="Stack">Optional stack trace populated only in development mode.</param>
public sealed record GrpcErrorPayload(
    GrpcStatusCode Status,
    string Code,
    string Message,
    string? Type = null,
    ReadOnlyMemory<byte> DetailsProto = default,
    string? Stack = null);
