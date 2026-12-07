using System.Diagnostics;
using System.Globalization;
using System.Text;
using Cails.Generators.Incremental;
using Cails.Generators.Tests.Helpers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;
using Xunit.Abstractions;

namespace Cails.Generators.Tests.Performance;

[Collection("PerformanceBenchmark")]
public sealed class GeneratorBenchmarkTests(ITestOutputHelper output)
{
    [Fact]
    public void FiftyServicesAndThreeHundredDtosMeetColdAndIncrementalLatencyBudgets()
    {
        var sources = BuildSyntheticSources(serviceCount: 50, dtoCount: 300, methodBodyVersion: 1);

        // Warm up Roslyn + generator JIT once before timing.
        _ = RoslynTestHost.RunGenerator(RoslynTestHost.CreateCompilation(sources.Take(2), assemblyName: "WarmupApp"));

        var generator = new CailsIncrementalGenerator().AsSourceGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);

        var bestColdMs = double.MaxValue;
        CSharpCompilation? latestColdCompilation = null;
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var freshCompilation = RoslynTestHost.CreateCompilation(sources, assemblyName: $"PerfBenchCold_{attempt}");
            GeneratorDriver freshDriver = CSharpGeneratorDriver.Create(generator);
            var swCold = Stopwatch.StartNew();
            freshDriver = freshDriver.RunGenerators(freshCompilation);
            swCold.Stop();
            driver = freshDriver;
            latestColdCompilation = freshCompilation;
            if (swCold.Elapsed.TotalMilliseconds < bestColdMs)
            {
                bestColdMs = swCold.Elapsed.TotalMilliseconds;
            }
        }

        var coldResult = driver.GetRunResult();
        Assert.Empty(coldResult.Diagnostics);
        Assert.Equal(4, coldResult.GeneratedTrees.Length);

        // Single-method edit in service #0 only (best of 2 edits to avoid transient OS scheduler preemption under parallel test runs).
        var bestIncrMs = double.MaxValue;
        var currentComp = latestColdCompilation!;
        for (var version = 2; version <= 3; version++)
        {
            var tree0 = currentComp.SyntaxTrees[0];
            var updatedSource0 = BuildServiceFile(serviceIndex: 0, dtosPerService: 6, methodBodyVersion: version);
            var updatedTree0 = CSharpSyntaxTree.ParseText(updatedSource0, (CSharpParseOptions)tree0.Options, path: tree0.FilePath);
            currentComp = currentComp.ReplaceSyntaxTree(tree0, updatedTree0);

            var swIncr = Stopwatch.StartNew();
            driver = driver.RunGenerators(currentComp);
            swIncr.Stop();
            if (swIncr.Elapsed.TotalMilliseconds < bestIncrMs)
            {
                bestIncrMs = swIncr.Elapsed.TotalMilliseconds;
            }
        }

        output.WriteLine($"50-service / 300-DTO cold pass (best of 2): {bestColdMs:F2} ms");
        output.WriteLine($"Single-method incremental edit pass (best of 2): {bestIncrMs:F2} ms");

        Assert.True(bestColdMs < 250.0, $"Cold pass took {bestColdMs:F2} ms (budget < 250 ms).");
        Assert.True(bestIncrMs < 25.0, $"Incremental pass took {bestIncrMs:F2} ms (budget < 25 ms).");
    }

    private static List<string> BuildSyntheticSources(int serviceCount, int dtoCount, int methodBodyVersion)
    {
        var dtosPerService = dtoCount / serviceCount;
        var list = new List<string>(serviceCount);
        for (var i = 0; i < serviceCount; i++)
        {
            list.Add(BuildServiceFile(i, dtosPerService, methodBodyVersion));
        }

        return list;
    }

    private static string BuildServiceFile(int serviceIndex, int dtosPerService, int methodBodyVersion)
    {
        var sb = new StringBuilder(2048);
        sb.Append("using System.Threading;\nusing System.Threading.Tasks;\nusing Cails.Core.Attributes;\n\n");
        sb.Append(CultureInfo.InvariantCulture, $"namespace Bench.S{serviceIndex};\n\n");
        for (var d = 0; d < dtosPerService; d++)
        {
            sb.Append(CultureInfo.InvariantCulture, $"public sealed record Dto_{serviceIndex}_{d}(int Id, string Label, double Score);\n");
        }

        sb.Append(CultureInfo.InvariantCulture, $"\n[CailsService]\npublic sealed class Service_{serviceIndex}\n{{\n");
        sb.Append(CultureInfo.InvariantCulture, $"    public Task<Dto_{serviceIndex}_0> EchoAsync(Dto_{serviceIndex}_1 input, CancellationToken ct)\n");
        sb.Append(CultureInfo.InvariantCulture, $"        => Task.FromResult(new Dto_{serviceIndex}_0(input.Id + {methodBodyVersion}, input.Label, input.Score));\n");
        sb.Append(CultureInfo.InvariantCulture, $"    public Dto_{serviceIndex}_2 Combine(Dto_{serviceIndex}_3 a, Dto_{serviceIndex}_4 b, Dto_{serviceIndex}_5? c = null)\n");
        sb.Append("        => new(a.Id + b.Id, c?.Label ?? a.Label, b.Score);\n");
        sb.Append("}\n");
        return sb.ToString();
    }
}
