using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Cails.Core.Attributes;
using SystemMonitor.Contracts;

namespace SystemMonitor.Services;

[CailsService]
public sealed class TelemetryService
{
    private readonly string _machineName = Environment.MachineName;
    private int _totalEmitted;

    public ValueTask<HostSummaryReply> GetHostSummaryAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(new HostSummaryReply(
            _machineName,
            RuntimeInformation.OSDescription,
            Environment.ProcessorCount));
    }

    public async IAsyncEnumerable<SystemMetricsSnapshot> StreamMetricsAsync(
        int intervalMs,
        int maxSamples,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        var delayMs = Math.Clamp(intervalMs, 5, 5000);
        var limit = maxSamples <= 0 ? int.MaxValue : maxSamples;
        using var current = Process.GetCurrentProcess();

        for (var i = 1; i <= limit && !ct.IsCancellationRequested; i++)
        {
            current.Refresh();
            var sampleIndex = Interlocked.Increment(ref _totalEmitted);
            yield return new SystemMetricsSnapshot(
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                Math.Round(current.WorkingSet64 / (1024.0 * 1024.0), 2),
                Math.Round(GC.GetTotalMemory(forceFullCollection: false) / (1024.0 * 1024.0), 2),
                current.Threads.Count,
                sampleIndex);

            if (i < limit)
            {
                await Task.Delay(delayMs, ct).ConfigureAwait(false);
            }
        }
    }
}
