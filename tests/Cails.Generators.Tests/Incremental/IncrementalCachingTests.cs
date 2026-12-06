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
}
