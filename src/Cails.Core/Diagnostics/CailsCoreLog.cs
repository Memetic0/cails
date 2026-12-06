using Cails.Core.Lifecycle.Types;
using Microsoft.Extensions.Logging;

namespace Cails.Core.Diagnostics;

internal static partial class CailsCoreLog
{
    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Starting Cails host '{ApplicationName}' ({ApplicationId}) on platform '{PlatformName}'")]
    public static partial void HostStarting(this ILogger logger, string applicationName, string applicationId, string platformName);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Debug, Message = "Cails host transitioned to state {State}")]
    public static partial void StateTransitioned(this ILogger logger, CailsAppState state);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Information, Message = "Secondary launch forwarded {ArgCount} argument(s) to primary instance")]
    public static partial void SecondaryInstanceForwarded(this ILogger logger, int argCount);

    [LoggerMessage(EventId = 1004, Level = LogLevel.Information, Message = "Cails host stopped with exit code {ExitCode}")]
    public static partial void HostStopped(this ILogger logger, int exitCode);

    [LoggerMessage(EventId = 1005, Level = LogLevel.Error, Message = "Unhandled exception during Cails ready lifecycle hook")]
    public static partial void ReadyHookFailed(this ILogger logger, Exception exception);

    [LoggerMessage(EventId = 2001, Level = LogLevel.Warning, Message = "Security: Dropped bridge message from untrusted origin '{Origin}' on window '{WindowId}'")]
    public static partial void UntrustedOriginMessageDropped(this ILogger logger, string origin, string windowId);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Warning, Message = "Security: Blocked navigation to disallowed URI '{TargetUri}' on window '{WindowId}'")]
    public static partial void NavigationBlocked(this ILogger logger, string targetUri, string windowId);

    [LoggerMessage(EventId = 2003, Level = LogLevel.Error, Message = "Unhandled exception during RPC invocation '{Service}.{Method}' (call {CallId})")]
    public static partial void RpcInvocationFailed(this ILogger logger, string service, string method, string callId, Exception exception);
}
