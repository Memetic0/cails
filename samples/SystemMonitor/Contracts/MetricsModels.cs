using Cails.Core.Attributes;

namespace SystemMonitor.Contracts;

public sealed record HostSummaryReply(
    [property: CailsField(1)] string MachineName,
    [property: CailsField(2)] string OsDescription,
    [property: CailsField(3)] int ProcessorCount);

public sealed record SystemMetricsSnapshot(
    [property: CailsField(1)] long TimestampUnixMs,
    [property: CailsField(2)] double WorkingSetMb,
    [property: CailsField(3)] double ManagedHeapMb,
    [property: CailsField(4)] int ThreadCount,
    [property: CailsField(5)] int SampleIndex);
