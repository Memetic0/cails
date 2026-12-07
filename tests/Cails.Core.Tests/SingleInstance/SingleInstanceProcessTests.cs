using System.Buffers.Binary;
using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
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

    [Fact]
    public async Task SingleInstanceEnforcesOwnerOnlyPermissionsRejectsWrongTokenAndSurvivesStalledClient()
    {
        if (OperatingSystem.IsWindows()) { return; }

        var socketDir = Path.Combine(Path.GetTempPath(), $"cails-si-sec-{Guid.NewGuid():N}");
        var appId = $"com.cails.sec.{Guid.NewGuid():N}";

        try
        {
            var received = new List<SecondInstanceEventArgs>();
            var realForwardedTcs = new TaskCompletionSource<SecondInstanceEventArgs>(TaskCreationOptions.RunContinuationsAsynchronously);

            var builder = CailsApp.CreateBuilder();
            builder.UsePlatform(new MockPlatformHost());
            builder.Options.ApplicationId = appId;
            builder.Options.SingleInstance = true;
            builder.Options.SingleInstanceSocketDirectory = socketDir;

            var app = builder.Build();
            app.SecondInstanceLaunched += (_, e) =>
            {
                lock (received) { received.Add(e); }
                if (e.Arguments.Contains("--legit")) { realForwardedTcs.TrySetResult(e); }
            };

            var readyTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            app.OnReady(_ => { readyTcs.TrySetResult(); return ValueTask.CompletedTask; });

            var runTask = app.RunAsync();
            await readyTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

            // 1. Verify directory is 0700 and lock/sock/token files are 0600 on Unix.
            const UnixFileMode expectedDirMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
            const UnixFileMode expectedFileMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            Assert.Equal(expectedDirMode, File.GetUnixFileMode(socketDir));

            var sockPath = Directory.GetFiles(socketDir, "*.sock").Single();
            var lockPath = Directory.GetFiles(socketDir, "*.lock").Single();
            var tokenPath = Directory.GetFiles(socketDir, "*.token").Single();
            Assert.Equal(expectedFileMode, File.GetUnixFileMode(sockPath));
            Assert.Equal(expectedFileMode, File.GetUnixFileMode(lockPath));
            Assert.Equal(expectedFileMode, File.GetUnixFileMode(tokenPath));

            // 2. Open a slow-loris stalled client sending only 2 bytes and holding the socket open.
            using var stalledSocket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            await stalledSocket.ConnectAsync(new UnixDomainSocketEndPoint(sockPath));
            await stalledSocket.SendAsync(new byte[] { 0x00, 0x01 }, SocketFlags.None);

            // 3. Send a forged frame with an invalid AuthToken — must be rejected without firing SecondInstanceLaunched.
            using (var forgedSocket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified))
            {
                await forgedSocket.ConnectAsync(new UnixDomainSocketEndPoint(sockPath));
                var forgedJson = Encoding.UTF8.GetBytes("""{"Arguments":["--forged"],"WorkingDirectory":"/tmp","AuthToken":"00000000000000000000000000000000"}""");
                var frame = new byte[4 + forgedJson.Length];
                BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(0, 4), forgedJson.Length);
                forgedJson.CopyTo(frame.AsSpan(4));
                await forgedSocket.SendAsync(frame, SocketFlags.None);
            }

            // 4. While stalledSocket is still open, send a legitimate frame with the real token — must succeed concurrently!
            var realToken = (await File.ReadAllTextAsync(tokenPath, Encoding.UTF8)).Trim();
            using (var legitSocket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified))
            {
                await legitSocket.ConnectAsync(new UnixDomainSocketEndPoint(sockPath));
                var legitJson = Encoding.UTF8.GetBytes($"{{\"Arguments\":[\"--legit\",\"/tmp/ok.md\"],\"WorkingDirectory\":\"/tmp\",\"AuthToken\":\"{realToken}\"}}");
                var frame = new byte[4 + legitJson.Length];
                BinaryPrimitives.WriteInt32LittleEndian(frame.AsSpan(0, 4), legitJson.Length);
                legitJson.CopyTo(frame.AsSpan(4));
                await legitSocket.SendAsync(frame, SocketFlags.None);
                var ack = new byte[1];
                var read = await legitSocket.ReceiveAsync(ack, SocketFlags.None);
                Assert.Equal(1, read);
                Assert.Equal(1, ack[0]);
            }

            var forwarded = await realForwardedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(["--legit", "/tmp/ok.md"], forwarded.Arguments);
            lock (received)
            {
                Assert.DoesNotContain(received, e => e.Arguments.Contains("--forged"));
            }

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
