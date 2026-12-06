using System.Diagnostics;
using Cails.Cli.Commands;
using Cails.Core.Hosting;
using Cails.Platform.Abstractions.Hosting.Types;
using Cails.Platform.Mock.Hosting;
using Xunit;

namespace Cails.Core.Tests.SingleInstance;

public sealed class SingleInstanceProcessTests
{
    [Fact]
    public async Task SingleInstanceSpawnsSecondProcessForwardsArgsAndExitsZero()
    {
        var socketDir = Path.Combine(Path.GetTempPath(), $"cails-si-{Guid.NewGuid():N}");
        Directory.CreateDirectory(socketDir);
        var appId = $"com.cails.test.{Guid.NewGuid():N}";

        try
        {
            var receivedTcs = new TaskCompletionSource<SecondInstanceEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);

            var builder = CailsApp.CreateBuilder();
            builder.UsePlatform(new MockPlatformHost());
            builder.Options.ApplicationId = appId;
            builder.Options.SingleInstance = true;
            builder.Options.SingleInstanceSocketDirectory = socketDir;

            var app = builder.Build();
            app.SecondInstanceLaunched += (_, e) => receivedTcs.TrySetResult(e);

            var readyTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            app.OnReady(_ => { readyTcs.TrySetResult(); return ValueTask.CompletedTask; });

            var runTask = app.RunAsync();
            await readyTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

            var cliDll = typeof(SingleInstanceProbeCommand).Assembly.Location;
            Assert.True(File.Exists(cliDll), $"Expected Cails.Cli.dll at '{cliDll}'.");

            using var child = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    ArgumentList =
                    {
                        cliDll,
                        SingleInstanceProbeCommand.CommandName,
                        appId,
                        socketDir,
                        "--open",
                        "/tmp/cails-note.md",
                    },
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                },
            };

            Assert.True(child.Start());
            await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(0, child.ExitCode);

            var forwarded = await receivedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(["--open", "/tmp/cails-note.md"], forwarded.Arguments);

            app.Quit(0);
            Assert.Equal(0, await runTask.WaitAsync(TimeSpan.FromSeconds(5)));
        }
        finally
        {
            if (Directory.Exists(socketDir))
            {
                Directory.Delete(socketDir, recursive: true);
            }
        }
    }
}
