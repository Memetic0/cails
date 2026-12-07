using System.Diagnostics;
using Xunit;

namespace Cails.Conformance.Tests.Samples;

public sealed class ShowcaseAppsSmokeTests
{
    [Theory]
    [InlineData("MarkdownNotes", "MarkdownNotes smoke OK")]
    [InlineData("SystemMonitor", "SystemMonitor smoke OK")]
    public async Task ShowcaseSampleRunsHeadlessSmokeVerificationWithEmbeddedAssets(string sampleName, string expectedMarker)
    {
        var repoRoot = FindRepoRoot();
        var configFolder = File.Exists(Path.Combine(repoRoot, "artifacts", "bin", sampleName, "release", $"{sampleName}.dll"))
            ? "release"
            : "debug";
        var dllPath = Path.Combine(repoRoot, "artifacts", "bin", sampleName, configFolder, $"{sampleName}.dll");
        Assert.True(File.Exists(dllPath), $"Expected compiled sample assembly at '{dllPath}'.");

        var psi = new ProcessStartInfo("dotnet", $"\"{dllPath}\" --smoke")
        {
            WorkingDirectory = Path.GetTempPath(),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to launch '{dllPath}'.");
        using var cts = new CancellationTokenSource(30_000);
        var stdoutTask = proc.StandardOutput.ReadToEndAsync(cts.Token);
        var stderrTask = proc.StandardError.ReadToEndAsync(cts.Token);
        await proc.WaitForExitAsync(cts.Token);

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        Assert.True(proc.ExitCode == 0, $"{sampleName} --smoke failed (exit={proc.ExitCode}):\nstdout:\n{stdout}\nstderr:\n{stderr}");
        Assert.Contains(expectedMarker, stdout, StringComparison.Ordinal);
        Assert.Contains("embeddedAssets=True", stdout, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Cails.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Cails.sln root directory.");
    }
}
