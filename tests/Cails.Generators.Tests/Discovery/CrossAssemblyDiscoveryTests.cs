using Cails.Generators.Emission;
using Cails.Generators.Tests.Helpers;
using Xunit;

namespace Cails.Generators.Tests.Discovery;

public sealed class CrossAssemblyDiscoveryTests
{
    [Fact]
    public void DiscoversSharedDtosErrorCodesAndEventsFromReferencedAssembly()
    {
        const string contractsSource = """
            using Cails.Core.Attributes;
            using Cails.Core.Exceptions;

            namespace SharedContracts;

            public sealed record QuotaDetails(int Current, int Limit);

            [CailsErrorCode("QUOTA_EXCEEDED")]
            public sealed class QuotaExceededException : CailsException
            {
                public QuotaExceededException(QuotaDetails details)
                    : base("QUOTA_EXCEEDED", "Quota exceeded", details)
                {
                    Details = details;
                }

                public new QuotaDetails Details { get; }
            }

            [CailsEvent("quota:warning")]
            public sealed record QuotaWarningEvent(string Tenant, int PercentUsed);

            public sealed record SharedReport(string Id, QuotaDetails Usage);
            """;

        const string appSource = """
            using System.Threading;
            using System.Threading.Tasks;
            using Cails.Core.Attributes;
            using SharedContracts;

            namespace HostApp;

            [CailsService]
            public sealed class BillingService
            {
                public Task<SharedReport> GetReportAsync(string tenant, CancellationToken ct)
                    => Task.FromResult(new SharedReport(tenant, new QuotaDetails(5, 10)));
            }
            """;

        var contractsCompilation = RoslynTestHost.CreateCompilation(contractsSource, assemblyName: "SharedContracts");
        Assert.Empty(contractsCompilation.GetDiagnostics().Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error));

        var appCompilation = RoslynTestHost.CreateCompilation(
            appSource,
            assemblyName: "HostApp",
            extraReferences: [contractsCompilation.ToMetadataReference()]);

        var result = RoslynTestHost.RunGenerator(appCompilation);
        Assert.Empty(result.Diagnostics);

        var protoCodecs = result.GeneratedTrees.Single(t => t.FilePath.EndsWith("CailsGeneratedProtoCodecs.g.cs", StringComparison.Ordinal)).GetText().ToString();
        Assert.Contains("global::SharedContracts.SharedReport", protoCodecs, StringComparison.Ordinal);
        Assert.Contains("global::SharedContracts.QuotaDetails", protoCodecs, StringComparison.Ordinal);
        Assert.Contains("global::SharedContracts.QuotaWarningEvent", protoCodecs, StringComparison.Ordinal);

        var tsFiles = TypeScriptBundleBuilder.GenerateFromCompilation(appCompilation).ToDictionary(f => f.RelativePath, f => f.Content);
        Assert.Contains("export interface SharedReport", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("export interface QuotaDetails", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("export interface QuotaWarningEvent", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("readonly \"QUOTA_EXCEEDED\": QuotaDetails;", tsFiles["errors.ts"], StringComparison.Ordinal);
        Assert.Contains("readonly \"quota:warning\": QuotaWarningEvent;", tsFiles["events.ts"], StringComparison.Ordinal);
        Assert.Contains("syntax = \"proto3\";", tsFiles["schema.proto"], StringComparison.Ordinal);
        Assert.Contains("service BillingService", tsFiles["schema.proto"], StringComparison.Ordinal);
    }

    [Fact]
    public void ReferencedAssemblyNamedSystemMonitorContractsIsNotSkippedByFrameworkPrefixFilter()
    {
        const string contractsSource = """
            using Cails.Core.Attributes;

            namespace SystemMonitor.Contracts;

            [CailsEvent("metrics:cpu")]
            public sealed record CpuMetricsEvent(int Percent);
            """;

        var contractsComp = RoslynTestHost.CreateCompilation(contractsSource, "SystemMonitor.Contracts");
        var hostComp = RoslynTestHost.CreateCompilation(
            "namespace HostApp; public static class Marker { }",
            "HostApp",
            extraReferences: [contractsComp.ToMetadataReference()]);

        var files = TypeScriptBundleBuilder.GenerateFromCompilation(hostComp).ToDictionary(f => f.RelativePath, f => f.Content);
        Assert.Contains("readonly \"metrics:cpu\": CpuMetricsEvent;", files["events.ts"], StringComparison.Ordinal);
        Assert.Contains("export interface CpuMetricsEvent", files["models.ts"], StringComparison.Ordinal);
    }
}
