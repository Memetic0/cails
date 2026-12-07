namespace Cails.Core.SingleInstance.Types;

internal sealed record SingleInstancePayload(string[] Arguments, string WorkingDirectory, string? AuthToken = null);
