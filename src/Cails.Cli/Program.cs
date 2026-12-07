using Cails.Cli.Commands;
using Cails.Cli.Parsing;

if (args.Length >= 1 && string.Equals(args[0], SingleInstanceProbeCommand.CommandName, StringComparison.Ordinal))
{
    return await SingleInstanceProbeCommand.ExecuteAsync(args);
}

var app = new CliApplication();
return await app.RunAsync(args, Console.Out, Console.Error);
