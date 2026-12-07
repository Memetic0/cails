using System.Globalization;
using Cails.Generators.Tests.Helpers;
using Microsoft.CodeAnalysis;
using Xunit;

namespace Cails.Generators.Tests.Diagnostics;

public sealed class CailsAnalyzerDiagnosticsTests
{
    [Fact]
    public void ReportsCails001ForUnsupportedParameterReturnAndNonStringDictionaryTypes()
    {
        const string source = """
            using System;
            using System.Collections.Generic;
            using Cails.Core.Attributes;

            namespace DiagApp;

            [CailsService]
            public sealed class BadTypesService
            {
                public nint ReturnPointer() => 0;
                public void TakeSpan(ReadOnlySpan<byte> span) { }
                public void TakeNonStringDict(Dictionary<int, string> map) { }
            }
            """;

        var result = RoslynTestHost.RunGenerator(RoslynTestHost.CreateCompilation(source));
        var cails001 = result.Diagnostics.Where(d => d.Id == "CAILS001").OrderBy(d => d.Location.GetLineSpan().StartLinePosition.Line).ToArray();

        Assert.Equal(3, cails001.Length);
        Assert.All(cails001, d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
        Assert.Equal(9, cails001[0].Location.GetLineSpan().StartLinePosition.Line);  // ReturnPointer
        Assert.Equal(10, cails001[1].Location.GetLineSpan().StartLinePosition.Line); // TakeSpan
        Assert.Equal(11, cails001[2].Location.GetLineSpan().StartLinePosition.Line); // TakeNonStringDict
    }

    [Fact]
    public void ReportsCails002ForOverloadCollisionAndAllowsDistinctAliasesOrIgnore()
    {
        const string source = """
            using Cails.Core.Attributes;

            namespace DiagApp;

            [CailsService]
            public sealed class OverloadService
            {
                public string Fetch(int id) => id.ToString();
                public string Fetch(string key) => key;

                [CailsMethod("FetchBySlug")]
                public string Fetch(string slug, bool strict) => slug;

                [CailsIgnore]
                public string Fetch(int id, int page, int size) => string.Empty;
            }
            """;

        var result = RoslynTestHost.RunGenerator(RoslynTestHost.CreateCompilation(source));
        var cails002 = result.Diagnostics.Where(d => d.Id == "CAILS002").ToArray();

        var diag = Assert.Single(cails002);
        Assert.Equal(DiagnosticSeverity.Error, diag.Severity);
        Assert.Equal(8, diag.Location.GetLineSpan().StartLinePosition.Line); // second Fetch(string)
    }

    [Fact]
    public void ReportsCails003ForStreamWithoutCancellationTokenAndBlockingSyncCall()
    {
        const string source = """
            using System.Collections.Generic;
            using System.Threading;
            using System.Threading.Tasks;
            using Cails.Core.Attributes;

            namespace DiagApp;

            [CailsService]
            public sealed class WarningService
            {
                public async IAsyncEnumerable<int> StreamWithoutCt()
                {
                    await Task.Yield();
                    yield return 1;
                }

                public int BlockingSync()
                {
                    return Task.FromResult(42).Result;
                }
            }
            """;

        var result = RoslynTestHost.RunGenerator(RoslynTestHost.CreateCompilation(source));
        var cails003 = result.Diagnostics.Where(d => d.Id == "CAILS003").OrderBy(d => d.Location.GetLineSpan().StartLinePosition.Line).ToArray();

        Assert.Equal(2, cails003.Length);
        Assert.All(cails003, d => Assert.Equal(DiagnosticSeverity.Warning, d.Severity));
        Assert.Equal(10, cails003[0].Location.GetLineSpan().StartLinePosition.Line);
        Assert.Equal(16, cails003[1].Location.GetLineSpan().StartLinePosition.Line);
    }

    [Fact]
    public void ReportsCails004WhenCancellationTokenPrecedesWireParameter()
    {
        const string source = """
            using System.Threading;
            using System.Threading.Tasks;
            using Cails.Core.Attributes;

            namespace DiagApp;

            [CailsService]
            public sealed class CtOrderService
            {
                public Task<string> BadOrder(CancellationToken ct, string name) => Task.FromResult(name);
                public Task<string> GoodOrder(string name, CancellationToken ct) => Task.FromResult(name);
            }
            """;

        var result = RoslynTestHost.RunGenerator(RoslynTestHost.CreateCompilation(source));
        var cails004 = result.Diagnostics.Where(d => d.Id == "CAILS004").ToArray();

        var diag = Assert.Single(cails004);
        Assert.Equal(DiagnosticSeverity.Error, diag.Severity);
        Assert.Equal(9, diag.Location.GetLineSpan().StartLinePosition.Line);
        Assert.Contains("ct", diag.GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsCails001ForJsonElementJsonDocumentJsonNodeAndObjectInMethodsAndDtoProperties()
    {
        const string source = """
            using System.Text.Json;
            using System.Text.Json.Nodes;
            using Cails.Core.Attributes;

            namespace BadJsonApp;

            public sealed class BadDto
            {
                public JsonElement Raw { get; set; }
                public object? Anything { get; set; }
            }

            [CailsService]
            public sealed class BadJsonService
            {
                public JsonElement ReturnElement() => default;
                public void TakeDocument(JsonDocument doc) { }
                public void TakeNode(JsonNode node) { }
                public void TakeObject(object value) { }
                public void TakeDto(BadDto dto) { }
            }
            """;

        var result = RoslynTestHost.RunGenerator(RoslynTestHost.CreateCompilation(source, "BadJsonApp"));
        var cails001 = result.Diagnostics.Where(d => d.Id == "CAILS001").ToArray();
        Assert.True(cails001.Length >= 5, $"Expected >= 5 CAILS001 diagnostics for JsonElement/JsonDocument/JsonNode/object, got {cails001.Length}.");
        Assert.All(cails001, d => Assert.Equal(DiagnosticSeverity.Error, d.Severity));
    }
}
