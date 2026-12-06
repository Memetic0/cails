using Cails.Generators.Emission;
using Cails.Generators.Incremental;
using Cails.Generators.Tests.Helpers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Cails.Generators.Tests.Snapshots;

public sealed class GeneratorSnapshotTests
{
    [Fact]
    public Task EmitsAotDispatcherAndDtoGraphForAllReturnShapesGenericsCyclesPolymorphismAndJsDoc()
    {
        const string source = """
            using System.Collections.Generic;
            using System.Runtime.CompilerServices;
            using System.Text.Json.Serialization;
            using System.Threading;
            using System.Threading.Tasks;
            using Cails.Core.Attributes;

            namespace SnapshotApp;

            /// <summary>Recursive category tree node.</summary>
            public sealed record TreeNode(
                string Name,
                IReadOnlyList<TreeNode> Children,
                TreeNode? Parent = null);

            /// <summary>Generic paginated wrapper.</summary>
            public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount);

            [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
            [JsonDerivedType(typeof(CircleShape), "circle")]
            [JsonDerivedType(typeof(RectShape), "rect")]
            public abstract record ShapeBase;
            public sealed record CircleShape(double Radius) : ShapeBase;
            public sealed record RectShape(double Width, double Height) : ShapeBase;

            public enum Priority { Low = 1, High = 2 }

            [JsonConverter(typeof(JsonStringEnumConverter))]
            public enum StatusTag { Draft, Published }

            /// <summary>Catalog service demonstrating all return shapes.</summary>
            [CailsService]
            public sealed class CatalogService
            {
                /// <summary>Synchronous void ping.</summary>
                public void Touch() { }

                /// <summary>Synchronous value return.</summary>
                /// <param name="priority">Priority level.</param>
                public TreeNode GetRoot(Priority priority = Priority.High)
                    => new("root", []);

                /// <summary>Async Task without result.</summary>
                public Task ClearAsync(CancellationToken ct) => Task.CompletedTask;

                /// <summary>Async Task with generic paged result.</summary>
                public Task<PagedResult<TreeNode>> ListAsync(StatusTag tag, CancellationToken ct)
                    => Task.FromResult(new PagedResult<TreeNode>([], 0));

                /// <summary>Async ValueTask without result.</summary>
                public ValueTask WarmAsync() => ValueTask.CompletedTask;

                /// <summary>Async ValueTask returning polymorphic union.</summary>
                public ValueTask<ShapeBase> GetShapeAsync()
                    => ValueTask.FromResult<ShapeBase>(new CircleShape(3.5));

                /// <summary>Async stream of integers.</summary>
                public async IAsyncEnumerable<int> CountAsync(int max, [EnumeratorCancellation] CancellationToken ct)
                {
                    for (var i = 0; i < max; i++)
                    {
                        await Task.Yield();
                        yield return i;
                    }
                }
            }
            """;

        var compilation = RoslynTestHost.CreateCompilation(source, assemblyName: "SnapshotApp");
        var generator = new CailsIncrementalGenerator().AsSourceGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGenerators(compilation);

        var runResult = driver.GetRunResult();
        Assert.Empty(runResult.Diagnostics);

        var tsFiles = TypeScriptBundleBuilder.GenerateFromCompilation(compilation).ToDictionary(f => f.RelativePath, f => f.Content);
        Assert.Contains("/** Recursive category tree node. */", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("export interface TreeNode", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("children: TreeNode[];", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("parent?: TreeNode | null;", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("export interface PagedResult<T>", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("export type ShapeBase = CircleShape | RectShape;", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("readonly kind: \"circle\";", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("Published = \"Published\"", tsFiles["models.ts"], StringComparison.Ordinal);
        Assert.Contains("@param priority Priority level.", tsFiles["CatalogService.ts"], StringComparison.Ordinal);

        return Verifier.Verify(new
        {
            ProtoCodecs = runResult.GeneratedTrees.Single(t => t.FilePath.EndsWith("CailsGeneratedProtoCodecs.g.cs", StringComparison.Ordinal)).GetText().ToString(),
            Registry = runResult.GeneratedTrees.Single(t => t.FilePath.EndsWith("CailsGeneratedRegistry.g.cs", StringComparison.Ordinal)).GetText().ToString(),
            Extensions = runResult.GeneratedTrees.Single(t => t.FilePath.EndsWith("CailsGeneratedServiceExtensions.g.cs", StringComparison.Ordinal)).GetText().ToString(),
            ModelsTs = tsFiles["models.ts"],
            CodecsTs = tsFiles["codecs.ts"],
            ServiceTs = tsFiles["CatalogService.ts"],
            SchemaProto = tsFiles["schema.proto"],
        }).UseDirectory("Verified");
    }
}
