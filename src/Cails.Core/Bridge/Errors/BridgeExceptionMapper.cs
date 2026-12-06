using System.Text.Json;
using System.Text.Json.Serialization;
using Cails.Core.Bridge.Protocol.Serialization;
using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.Exceptions;
using Cails.Core.Security.Types;

namespace Cails.Core.Bridge.Errors;

/// <summary>
/// Default <see cref="IBridgeExceptionMapper"/> translating <see cref="CailsException"/>,
/// <see cref="OperationCanceledException"/>, and unhandled exceptions with Release redaction
/// and reflection-free AOT serialization of structured error details.
/// </summary>
public sealed class BridgeExceptionMapper : IBridgeExceptionMapper
{
    private readonly CailsSecurityOptions _securityOptions;
    private readonly IReadOnlyList<JsonSerializerContext> _jsonContexts;

    /// <summary>
    /// Initializes a new instance of the <see cref="BridgeExceptionMapper"/> class.
    /// </summary>
    /// <param name="securityOptions">Security options controlling exception stack trace redaction.</param>
    /// <param name="jsonContexts">Optional source-generated JSON serializer contexts used to serialize structured error details.</param>
    public BridgeExceptionMapper(
        CailsSecurityOptions? securityOptions = null,
        IEnumerable<JsonSerializerContext>? jsonContexts = null)
    {
        _securityOptions = securityOptions ?? new CailsSecurityOptions();
        _jsonContexts = jsonContexts is not null ? [.. jsonContexts] : [];
    }

    /// <inheritdoc />
    public WireErrorPayload Map(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is OperationCanceledException)
        {
            return new WireErrorPayload(
                Code: "CANCELLED",
                Msg: "The operation was cancelled.",
                Type: nameof(OperationCanceledException));
        }

        var includeStack = _securityOptions.IncludeExceptionDetails || _securityOptions.IsDevelopment;

        if (exception is CailsException cailsEx)
        {
            return new WireErrorPayload(
                Code: cailsEx.Code,
                Msg: cailsEx.Message,
                Type: cailsEx.GetType().Name,
                Details: SerializeDetails(cailsEx.Details),
                Stack: includeStack ? cailsEx.StackTrace : null);
        }

        if (includeStack)
        {
            return new WireErrorPayload(
                Code: "INTERNAL_ERROR",
                Msg: exception.Message,
                Type: exception.GetType().Name,
                Stack: exception.StackTrace);
        }

        return new WireErrorPayload(
            Code: "INTERNAL_ERROR",
            Msg: "An unexpected internal error occurred.",
            Type: "InternalError",
            Stack: null);
    }

    private JsonElement? SerializeDetails(object? details)
    {
        if (details is null)
        {
            return null;
        }

        if (details is JsonElement element)
        {
            return element.Clone();
        }

        var runtimeType = details.GetType();
        foreach (var ctx in _jsonContexts)
        {
            var typeInfo = ctx.GetTypeInfo(runtimeType);
            if (typeInfo is not null)
            {
                return JsonSerializer.SerializeToElement(details, typeInfo);
            }
        }

        var fallbackInfo = CailsProtocolJsonContext.Default.GetTypeInfo(runtimeType);
        if (fallbackInfo is not null)
        {
            return JsonSerializer.SerializeToElement(details, fallbackInfo);
        }

        return JsonSerializer.SerializeToElement(details.ToString() ?? string.Empty, CailsProtocolJsonContext.Default.String);
    }
}
