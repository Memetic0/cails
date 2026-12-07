using System.Diagnostics;
using Cails.Conformance.Tests.Harness;
using Cails.Platform.MacOS.Hosting;
using Cails.Platform.MacOS.WebView;
using Xunit;

namespace Cails.Conformance.Tests.MacOS;

public sealed class MacOSBackendTests
{
    [Fact]
    public async Task SchemeTaskTrackerPreventsDoubleFinishOrPostCancelCompletionUnderConcurrency()
    {
        var tracker = new MacOSSchemeTaskTracker();
        const int taskCount = 1000;
        var completedCount = 0;
        var cancelledCount = 0;

        var workers = new Task[taskCount];
        for (var i = 1; i <= taskCount; i++)
        {
            var handle = (nint)(i * 16);
            Assert.True(tracker.StartTask(handle));

            workers[i - 1] = Task.Run(() =>
            {
                var winnerA = 0;
                var winnerB = 0;
                Parallel.Invoke(
                    () =>
                    {
                        if (tracker.TryCompleteTask(handle))
                        {
                            Interlocked.Increment(ref winnerA);
                            Interlocked.Increment(ref completedCount);
                        }
                    },
                    () =>
                    {
                        if (tracker.CancelTask(handle))
                        {
                            Interlocked.Increment(ref winnerB);
                            Interlocked.Increment(ref cancelledCount);
                        }
                    });

                // Strictly at-most-once ownership: either didFinish OR stopURLSchemeTask won, never both.
                Assert.Equal(1, winnerA + winnerB);
                Assert.False(tracker.TryCompleteTask(handle));
            });
        }

        await Task.WhenAll(workers);
        Assert.Equal(0, tracker.ActiveCount);
        Assert.Equal(taskCount, completedCount + cancelledCount);
    }

    [Fact]
    public void MacOSPlatformHostReportsExpectedIdentityAndUniversalBuildTargets()
    {
        var host = new MacOSPlatformHost();
        Assert.Equal("macOS.WKWebView", host.PlatformName);

        var repoRoot = FindRepoRoot();
        var cmake = File.ReadAllText(Path.Combine(repoRoot, "native", "macos", "CMakeLists.txt"));
        var csproj = File.ReadAllText(Path.Combine(repoRoot, "src", "Cails.Platform.MacOS", "Cails.Platform.MacOS.csproj"));

        Assert.Contains("arm64;x86_64", cmake, StringComparison.Ordinal);
        Assert.Contains("lipo -create", csproj, StringComparison.Ordinal);
        Assert.Contains("-arch arm64", csproj, StringComparison.Ordinal);
        Assert.Contains("-arch x86_64", csproj, StringComparison.Ordinal);
    }

    [MacOSOnlyFact]
    public void MacOSNativeArchiveContainsBothArm64AndX64Slices()
    {
        var archive = Path.Combine(FindRepoRoot(), "artifacts", "native", "macos", "libcails_macos.a");
        Assert.True(File.Exists(archive), $"Expected universal macOS native archive at '{archive}'.");

        var psi = new ProcessStartInfo("lipo") { RedirectStandardOutput = true, UseShellExecute = false };
        psi.ArgumentList.Add("-archs");
        psi.ArgumentList.Add(archive);
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to invoke lipo.");
        var archs = proc.StandardOutput.ReadToEnd();
        proc.WaitForExit();
        Assert.Equal(0, proc.ExitCode);
        Assert.Contains("arm64", archs, StringComparison.Ordinal);
        Assert.Contains("x86_64", archs, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Cails.sln"))) { return dir.FullName; }
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Unable to locate Cails.sln");
    }
}
