using Cails.Generators.Incremental;
using Cails.Generators.Tests.Helpers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Cails.Generators.Tests.Incremental;

public sealed class IncrementalCachingTests
{
    [Fact]
    public void EditingMethodBodyWithoutChangingSignatureHitsIncrementalCache()
    {
        const string sourceV1 = """
            using Cails.Core.Attributes;

            namespace SampleApp;

            public sealed record Greeting(string Text);

            [CailsService]
            public sealed class GreetService
            {
                /// <summary>Returns a greeting.</summary>
                public Greeting SayHello(string name)
                {
                    return new Greeting("Hello v1, " + name);
                }
            }
            """;

        const string sourceV2 = """
            using Cails.Core.Attributes;

            namespace SampleApp;

            public sealed record Greeting(string Text);

            [CailsService]
            public sealed class GreetService
            {
                /// <summary>Returns a greeting.</summary>
                public Greeting SayHello(string name)
                {
                    var trimmed = name.Trim();
                    return new Greeting("Hello v2, " + trimmed);
                }
            }
            """;

        var comp1 = RoslynTestHost.CreateCompilation(sourceV1);
        var generator = new CailsIncrementalGenerator().AsSourceGenerator();
        var options = new GeneratorDriverOptions(
            disabledOutputs: IncrementalGeneratorOutputKind.None,
            trackIncrementalGeneratorSteps: true);

        GeneratorDriver driver = CSharpGeneratorDriver.Create([generator], driverOptions: options);
        driver = driver.RunGenerators(comp1);
        var run1 = driver.GetRunResult().Results.Single();
        Assert.Equal(4, run1.GeneratedSources.Length);

        var tree1 = comp1.SyntaxTrees.Single();
        var tree2 = CSharpSyntaxTree.ParseText(sourceV2, (CSharpParseOptions)tree1.Options, path: tree1.FilePath);
        var comp2 = comp1.ReplaceSyntaxTree(tree1, tree2);

        driver = driver.RunGenerators(comp2);
        var run2 = driver.GetRunResult().Results.Single();

        // Downstream combined model & source outputs must be Cached / Unchanged when only a method body changed.
        var combinedStep = run2.TrackedSteps["CailsCombinedModel"].Single();
        Assert.All(combinedStep.Outputs, o =>
            Assert.True(
                o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged,
                $"Expected Cached/Unchanged on CailsCombinedModel, got {o.Reason}."));

        var outputSteps = run2.TrackedOutputSteps.Values.SelectMany(steps => steps).ToList();
        Assert.NotEmpty(outputSteps);
        Assert.All(outputSteps, step =>
            Assert.All(step.Outputs, o =>
                Assert.True(
                    o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged,
                    $"Expected Cached/Unchanged on generated output, got {o.Reason}.")));
    }

    [Fact]
    public void IncrementalReRunUpdatesDiagnosticLineSpansAndHonorsPragmaWarningDisable()
    {
        const string sourceV1 = """
            using System.Threading.Tasks;
            using Cails.Core.Attributes;

            namespace SpanApp;

            [CailsService]
            public sealed class SpanService
            {
                public int Blocking() => Task.FromResult(1).Result;
            }
            """;

        const string sourceV2 = """
            using System.Threading.Tasks;
            using Cails.Core.Attributes;

            namespace SpanApp;

            [CailsService]
            public sealed class SpanService
            {



                public int Blocking() => Task.FromResult(1).Result;
            }
            """;

        const string sourceSuppressed = """
            using System.Threading.Tasks;
            using Cails.Core.Attributes;

            namespace SpanApp;

            [CailsService]
            public sealed class SpanService
            {
            #pragma warning disable CAILS003
                public int Blocking() => Task.FromResult(1).Result;
            #pragma warning restore CAILS003
            }
            """;

        var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new CailsIncrementalGenerator().AsSourceGenerator()], parseOptions: parseOptions);

        var c1 = RoslynTestHost.CreateCompilation(sourceV1, "SpanApp");
        driver = driver.RunGenerators(c1);
        var d1 = Assert.Single(driver.GetRunResult().Diagnostics, d => d.Id == "CAILS003");
        var line1 = d1.Location.GetLineSpan().StartLinePosition.Line;

        var c2 = c1.ReplaceSyntaxTree(c1.SyntaxTrees.Single(), CSharpSyntaxTree.ParseText(sourceV2, parseOptions, path: "File0.cs"));
        driver = driver.RunGenerators(c2);
        var d2 = Assert.Single(driver.GetRunResult().Diagnostics, d => d.Id == "CAILS003");
        var line2 = d2.Location.GetLineSpan().StartLinePosition.Line;
        Assert.Equal(line1 + 3, line2);

        var c3 = c2.ReplaceSyntaxTree(c2.SyntaxTrees.Single(), CSharpSyntaxTree.ParseText(sourceSuppressed, parseOptions, path: "File0.cs"));
        driver = driver.RunGenerators(c3);
        Assert.DoesNotContain(driver.GetRunResult().Diagnostics, d => d.Id == "CAILS003");
    }
}
