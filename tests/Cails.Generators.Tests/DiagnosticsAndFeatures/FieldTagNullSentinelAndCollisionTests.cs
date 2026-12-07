using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Cails.Core.Bridge.Invocation;
using Cails.Core.Bridge.Protobuf;
using Cails.Generators.Incremental;
using Cails.Generators.Tests.Helpers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cails.Generators.Tests.DiagnosticsAndFeatures;

public sealed class FieldTagNullSentinelAndCollisionTests
{
    [Fact]
    public async Task NullableDefaultParameterDistinguishesExplicitNullFromOmittedArgument()
    {
        const string source = """
            using System.Threading;
            using System.Threading.Tasks;
            using Cails.Core.Attributes;

            namespace NullSentinelApp;

            [CailsService]
            public sealed class TagService
            {
                public ValueTask<string> FormatAsync(string? tag = "fallback", CancellationToken ct = default)
                    => ValueTask.FromResult(tag is null ? "<NULL>" : tag);
            }
            """;

        var comp = RoslynTestHost.CreateCompilation(source, "NullSentinelApp", extraReferences: GetEmitReferences());
        var parseOpts = (CSharpParseOptions)comp.SyntaxTrees[0].Options;
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new CailsIncrementalGenerator().AsSourceGenerator()], parseOptions: parseOpts);
        driver = driver.RunGeneratorsAndUpdateCompilation(comp, out var updatedComp, out var genDiags);
        Assert.Empty(genDiags);
        var run = driver.GetRunResult();

        var registryCode = run.GeneratedTrees.Single(t => t.FilePath.EndsWith("CailsGeneratedRegistry.g.cs", StringComparison.Ordinal)).GetText().ToString();
        var manifestCode = run.GeneratedTrees.Single(t => t.FilePath.EndsWith("CailsGeneratedBindingsManifest.g.cs", StringComparison.Ordinal)).GetText().ToString();
        Assert.Contains("case 1001:", registryCode, StringComparison.Ordinal);
        Assert.Contains("writeBoolField(1001, true)", manifestCode, StringComparison.Ordinal);
        Assert.Contains("tag_is_null = 1001;", manifestCode, StringComparison.Ordinal);

        // Compile and invoke generated invoker directly: empty payload -> "fallback", field 1001 = true -> "<NULL>", field 1 = "hi" -> "hi".
        using var pe = new MemoryStream();
        var emit = updatedComp.Emit(pe);
        Assert.True(emit.Success, string.Join('\n', emit.Diagnostics));

        var asm = System.Reflection.Assembly.Load(pe.ToArray());
        var svcType = asm.GetType("NullSentinelApp.TagService")!;
        var regType = asm.GetTypes().Single(t => typeof(IServiceInvokerRegistrar).IsAssignableFrom(t) && !t.IsAbstract);
        var registry = new ServiceInvokerRegistry();
        var registrar = (IServiceInvokerRegistrar)Activator.CreateInstance(regType)!;
        registrar.Register(registry);

        var services = new ServiceCollection();
        services.AddSingleton(svcType);
        await using var sp = services.BuildServiceProvider();
        Assert.True(registry.TryGet("TagService", "FormatAsync", out var invoker));
        var ctx = new CallContext("c1", "w1", new Uri("cails://app/"), sp, CancellationToken.None);

        static string DecodeStr(ReadOnlyMemory<byte> bytes)
        {
            var r = new ProtoReader(bytes.Span);
            return r.TryReadTag(out var f, out _) && f == 1 ? r.ReadString() : string.Empty;
        }

        // Omitted -> default "fallback"
        Assert.Equal("fallback", DecodeStr(await invoker!.InvokeAsync(ReadOnlyMemory<byte>.Empty, ctx)));

        // Explicit null sentinel (tag 1001 = true) -> "<NULL>"
        var nullWriter = new ProtoWriter(16);
        nullWriter.WriteBoolField(1001, true);
        Assert.Equal("<NULL>", DecodeStr(await invoker.InvokeAsync(nullWriter.WrittenMemory, ctx)));

        // Explicit value (tag 1 = "custom") -> "custom"
        var valWriter = new ProtoWriter(16);
        valWriter.WriteStringField(1, "custom");
        Assert.Equal("custom", DecodeStr(await invoker.InvokeAsync(valWriter.WrittenMemory, ctx)));
        _ = parseOpts;
    }

    [Fact]
    public void InvalidReservedAndDuplicateFieldTagsReportCails005()
    {
        const string source = """
            using Cails.Core.Attributes;

            namespace BadTagApp;

            public sealed record BadDto(
                [property: CailsField(0)] string ZeroTag,
                [property: CailsField(19000)] string ReservedTag,
                [property: CailsField(2)] string FirstTwo,
                [property: CailsField(2)] string DuplicateTwo);

            [CailsService]
            public sealed class BadTagService
            {
                public BadDto Echo([CailsField(1001)] string sentinelConflict, BadDto dto) => dto;
            }
            """;

        var run = RoslynTestHost.RunGenerator(RoslynTestHost.CreateCompilation(source, "BadTagApp"));
        var cails005 = run.Diagnostics.Where(d => d.Id == "CAILS005").ToList();
        Assert.True(cails005.Count >= 4, $"Expected >= 4 CAILS005 diagnostics, got {cails005.Count}: {string.Join("; ", cails005)}");
    }

    [Fact]
    public void CrossNamespaceDtoCollisionsReportCails006AndDisambiguateNames()
    {
        const string source = """
            using Cails.Core.Attributes;

            namespace Alpha { public sealed record Item([property: CailsField(1)] int A); }
            namespace Beta { public sealed record Item([property: CailsField(1)] string B); }

            namespace CollisionApp
            {
                [CailsService]
                public sealed class AlphaService { public Alpha.Item GetA() => new(1); }

                [CailsService]
                public sealed class BetaService { public Beta.Item GetB() => new("x"); }
            }
            """;

        var run = RoslynTestHost.RunGenerator(RoslynTestHost.CreateCompilation(source, "CollisionApp"));
        Assert.Contains(run.Diagnostics, d => d.Id == "CAILS006");
        var manifest = run.GeneratedTrees.Single(t => t.FilePath.EndsWith("CailsGeneratedBindingsManifest.g.cs", StringComparison.Ordinal)).GetText().ToString();
        Assert.Contains("export interface BetaItem", manifest, StringComparison.Ordinal);
    }

    [Fact]
    public void SemanticBlockingAnalyzerAllowsDtoResultPropertyWhileFlaggingTaskResult()
    {
        const string source = """
            using System.Threading.Tasks;
            using Cails.Core.Attributes;

            namespace BlockingCheckApp;

            public sealed record OperationOutput([property: CailsField(1)] string Result);

            [CailsService]
            public sealed class BlockingCheckService
            {
                public string ReadDtoResult(OperationOutput output) => output.Result;
                public int BlockOnTask() => Task.FromResult(42).Result;
            }
            """;

        var run = RoslynTestHost.RunGenerator(RoslynTestHost.CreateCompilation(source, "BlockingCheckApp"));
        var cails003 = run.Diagnostics.Where(d => d.Id == "CAILS003").ToList();
        Assert.Single(cails003);
        Assert.Contains("BlockOnTask", cails003[0].GetMessage(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    [Fact]
    public void DerivedBeforeBasePolymorphicDiscoveryAndReadOnlyMemoryByteCompileCleanly()
    {
        const string source = """
            using System;
            using System.Text.Json.Serialization;
            using Cails.Core.Attributes;

            namespace PolyOrderApp;

            [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
            [JsonDerivedType(typeof(CircleNode), "circle")]
            [JsonDerivedType(typeof(BoxNode), "box")]
            public abstract record ShapeNode;

            public sealed record CircleNode([property: CailsField(1)] double Radius) : ShapeNode;
            public sealed record BoxNode([property: CailsField(1)] double Side) : ShapeNode;

            [CailsService]
            public sealed class ShapeService
            {
                public CircleNode GetCircleFirst() => new(3.5);
                public ShapeNode GetUnionSecond() => new BoxNode(2.0);
                public ReadOnlyMemory<byte> EchoBytes(ReadOnlyMemory<byte> input) => input;
            }
            """;

        var comp = RoslynTestHost.CreateCompilation(source, "PolyOrderApp", extraReferences: GetEmitReferences());
        var parseOpts = (CSharpParseOptions)comp.SyntaxTrees[0].Options;
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new CailsIncrementalGenerator().AsSourceGenerator()], parseOptions: parseOpts);
        driver = driver.RunGeneratorsAndUpdateCompilation(comp, out var updated, out var genDiags);
        Assert.Empty(genDiags);
        var run = driver.GetRunResult();

        var errors = updated.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        Assert.Empty(errors);

        var manifest = run.GeneratedTrees.Single(t => t.FilePath.EndsWith("CailsGeneratedBindingsManifest.g.cs", StringComparison.Ordinal)).GetText().ToString();
        Assert.Contains("readonly kind: \\\"circle\\\";", manifest, StringComparison.Ordinal);
        Assert.Contains("readonly kind: \\\"box\\\";", manifest, StringComparison.Ordinal);
    }

    [Fact]
    public void StripBindingsMetadataBuildPropertyOmitsAssemblyMetadataAttributes()
    {
        const string source = """
            using Cails.Core.Attributes;
            namespace StripApp;
            [CailsService]
            public sealed class PingService { public string Ping() => "ok"; }
            """;

        var comp = RoslynTestHost.CreateCompilation(source, "StripApp");
        var generator = new CailsIncrementalGenerator().AsSourceGenerator();
        var optionsProvider = new InMemoryAnalyzerConfigOptionsProvider(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["build_property.CailsStripBindingsMetadata"] = "true",
        });

        GeneratorDriver driver = CSharpGeneratorDriver.Create([generator], optionsProvider: optionsProvider);
        driver = driver.RunGenerators(comp);
        var manifest = driver.GetRunResult().GeneratedTrees
            .Single(t => t.FilePath.EndsWith("CailsGeneratedBindingsManifest.g.cs", StringComparison.Ordinal))
            .GetText().ToString();

        Assert.DoesNotContain("AssemblyMetadata(\"Cails.Binding:", manifest, StringComparison.Ordinal);
    }

    private static IEnumerable<MetadataReference> GetEmitReferences()
    {
        var tpa = ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES"))?.Split(Path.PathSeparator) ?? [];
        var needed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System.ComponentModel",
            "Microsoft.Extensions.DependencyInjection.Abstractions",
            "Microsoft.Extensions.DependencyInjection",
        };
        foreach (var path in tpa)
        {
            if (File.Exists(path) && needed.Contains(Path.GetFileNameWithoutExtension(path)))
            {
                yield return MetadataReference.CreateFromFile(path);
            }
        }
    }

    private sealed class InMemoryAnalyzerConfigOptionsProvider(IReadOnlyDictionary<string, string> globalValues) : AnalyzerConfigOptionsProvider
    {
        private readonly AnalyzerConfigOptions _global = new InMemoryOptions(globalValues);
        private readonly AnalyzerConfigOptions _empty = new InMemoryOptions(new Dictionary<string, string>());

        public override AnalyzerConfigOptions GlobalOptions => _global;
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _empty;
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _empty;

        private sealed class InMemoryOptions(IReadOnlyDictionary<string, string> values) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value) => values.TryGetValue(key, out value);
        }
    }
}
