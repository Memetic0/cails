using Cails.Cli.Commands;

if (args.Length >= 1 && string.Equals(args[0], SingleInstanceProbeCommand.CommandName, StringComparison.Ordinal))
{
    return await SingleInstanceProbeCommand.ExecuteAsync(args);
}

Console.WriteLine("Cails CLI 0.1.0 (Phase 0/1 Foundation)");
return 0;
