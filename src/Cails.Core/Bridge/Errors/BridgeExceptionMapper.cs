using Cails.Core.Bridge.Protocol.Types;
using Cails.Core.Exceptions;
using Cails.Core.Security.Types;

namespace Cails.Core.Bridge.Errors;

/// <summary>
/// Default <see cref="IBridgeExceptionMapper"/> translating <see cref="CailsException"/>,
/// <see cref="OperationCanceledException"/>, and unhandled exceptions with Release redaction.
/// </summary>
public sealed class BridgeExceptionMapper : IBridgeExceptionMapper
{
    private readonly CailsSecurityOptions _securityOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="BridgeExceptionMapper"/> class.
    /// </summary>
    /// <param name="securityOptions">Security options controlling exception stack trace redaction.</param>
    public BridgeExceptionMapper(CailsSecurityOptions? securityOptions = null)
    {
        _securityOptions = securityOptions ?? new CailsSecurityOptions();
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
}
