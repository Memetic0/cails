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

        var jsonCtx = result.GeneratedTrees.Single(t => t.FilePath.EndsWith("CailsGeneratedJsonContext.g.cs", StringComparison.Ordinal)).GetText().ToString();
        Assert.Contains("typeof(global::SharedContracts.SharedReport)", jsonCtx, StringComparison.Ordinal);
        Assert.Contains("typeof(global::SharedContracts.QuotaDetails)", jsonCtx, StringComparison.Ordinal);
        Assert.Contains("typeof(global::SharedContracts.QuotaWarningEvent)", jsonCtx, StringComparison.Ordinal);

        var tsFiles = TypeScriptBundleBuilder.GenerateFromCompilation(appCompilation).ToDictionary(f => f.RelativePath, f => f.Content);
        Assert.Contains("export interface SharedReport", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("export interface QuotaDetails", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("export interface QuotaWarningEvent", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("readonly \"QUOTA_EXCEEDED\": QuotaDetails;", tsFiles["errors.ts"], StringComparison.Ordinal);
        Assert.Contains("readonly \"quota:warning\": QuotaWarningEvent;", tsFiles["events.ts"], StringComparison.Ordinal);
    }
}
