using Cails.Core.SingleInstance;

namespace Cails.Cli.Commands;

/// <summary>
/// Internal CLI subcommand used by integration tests to verify multi-process single-instance argument forwarding.
/// </summary>
public static class SingleInstanceProbeCommand
{
    public const string CommandName = "__single-instance-probe";

    public static async Task<int> ExecuteAsync(string[] args)
    {
        if (args.Length < 3)
        {
            return 1;
        }

        var appId = args[1];
        var socketDir = args[2];
        var forwardedArgs = args.Skip(3).ToArray();

        await using var coordinator = new SingleInstanceCoordinator(appId, socketDir);
        var acquired = await coordinator.TryAcquireOrForwardAsync(forwardedArgs, Environment.CurrentDirectory);
        return acquired ? 2 : 0;
    }
}
