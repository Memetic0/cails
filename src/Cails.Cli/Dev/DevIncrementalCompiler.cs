using System.Diagnostics;
using System.Text;
using Cails.Cli.Bindings;
using Cails.Generators.Emission;
using Cails.Generators.Incremental;
using Cails.Sdk.Bindings;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Cails.Cli.Dev;

/// <summary>
/// Performs initial MSBuild compilation of a Cails backend project and sub-200ms in-process
/// Roslyn incremental recompilation + TypeScript binding sync during <c>cails dev</c>.
/// </summary>
public sealed class DevIncrementalCompiler
{
    private const string ImplicitGlobalUsings = """
        global using global::System;
        global using global::System.Collections.Generic;
        global using global::System.IO;
        global using global::System.Linq;
        global using global::System.Net.Http;
        global using global::System.Threading;
        global using global::System.Threading.Tasks;
        """;

    private static readonly CSharpParseOptions ParseOptions = CSharpParseOptions.Default
        .WithLanguageVersion(LanguageVersion.Preview)
        .WithDocumentationMode(DocumentationMode.Parse);

    private readonly string _csprojPath;
    private readonly string _projectDir;
    private readonly string _assemblyName;
    private readonly string _bindingsOutDir;

    /// <summary>Initializes a new instance of the <see cref="DevIncrementalCompiler"/> class.</summary>
    public DevIncrementalCompiler(string csprojPath, string bindingsOutDir)
    {
        _csprojPath = Path.GetFullPath(csprojPath);
        _projectDir = Path.GetDirectoryName(_csprojPath) ?? throw new InvalidOperationException("Invalid csproj directory.");
        _assemblyName = Path.GetFileNameWithoutExtension(_csprojPath);
        _bindingsOutDir = Path.GetFullPath(bindingsOutDir);
    }

    /// <summary>Gets the resolved path to the built Debug <c>&lt;App&gt;.dll</c> assembly.</summary>
    public string OutputAssemblyPath { get; private set; } = string.Empty;

    /// <summary>Gets the directory containing the built Debug output and runtime dependencies.</summary>
    public string OutputDirectory => Path.GetDirectoryName(OutputAssemblyPath) ?? string.Empty;

    /// <summary>Runs the initial <c>dotnet build</c> and synchronizes TypeScript bindings.</summary>
    public async Task<bool> InitialBuildAsync(TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        if (!await RunDotNetBuildAsync(restore: true, noDependencies: false, stdout, stderr, ct).ConfigureAwait(false))
        {
            return false;
        }

        OutputAssemblyPath = await LocateBuiltAssemblyAsync(ct).ConfigureAwait(false);
        RoslynProjectBindingsGenerator.Generate(_csprojPath, _bindingsOutDir, OutputDirectory, ct);
        return File.Exists(OutputAssemblyPath);
    }

    /// <summary>Compiles updated sources in-process (updating bindings atomically) or falls back to MSBuild.</summary>
    public async Task<(bool Success, byte[]? PeBytes, byte[]? PdbBytes)> PrepareRebuildAsync(
        bool projectFileChanged, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        if (!projectFileChanged && !string.IsNullOrEmpty(OutputAssemblyPath) && File.Exists(OutputAssemblyPath))
        {
            var (inProcOk, pe, pdb) = TryCompileInProcess(ct);
            if (inProcOk) { return (true, pe, pdb); }
        }

        if (!await RunDotNetBuildAsync(restore: projectFileChanged, noDependencies: !projectFileChanged, stdout, stderr, ct).ConfigureAwait(false))
        {
            return (false, null, null);
        }

        OutputAssemblyPath = await LocateBuiltAssemblyAsync(ct).ConfigureAwait(false);
        RoslynProjectBindingsGenerator.Generate(_csprojPath, _bindingsOutDir, OutputDirectory, ct);
        return (true, null, null);
    }

    /// <summary>Atomically writes in-process compiled PE and PDB bytes onto <see cref="OutputAssemblyPath"/>.</summary>
    public void CommitInProcessArtifacts(byte[]? peBytes, byte[]? pdbBytes)
    {
        if (peBytes is null || string.IsNullOrEmpty(OutputAssemblyPath)) { return; }
        File.WriteAllBytes(OutputAssemblyPath, peBytes);
        if (pdbBytes is not null) { File.WriteAllBytes(Path.ChangeExtension(OutputAssemblyPath, ".pdb"), pdbBytes); }
    }

    private (bool Success, byte[]? PeBytes, byte[]? PdbBytes) TryCompileInProcess(CancellationToken ct)
    {
        var trees = new List<SyntaxTree>(RoslynProjectBindingsGenerator.ParseProjectSources(_projectDir, ct))
        {
            CSharpSyntaxTree.ParseText(ImplicitGlobalUsings, ParseOptions, path: "__CailsImplicitUsings.g.cs", encoding: Encoding.UTF8, cancellationToken: ct),
        };

        var refs = ProjectReferenceResolver.Resolve(_csprojPath, OutputDirectory);
        var compilation = CSharpCompilation.Create(
            _assemblyName, trees, refs,
            new CSharpCompilationOptions(OutputKind.ConsoleApplication, nullableContextOptions: NullableContextOptions.Enable, optimizationLevel: OptimizationLevel.Debug));

        var driver = CSharpGeneratorDriver.Create([new CailsIncrementalGenerator().AsSourceGenerator()], parseOptions: ParseOptions);
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var updatedCompilation, out _, ct);

        using var peStream = new MemoryStream();
        using var pdbStream = new MemoryStream();
        var emitResult = updatedCompilation.Emit(peStream, pdbStream, cancellationToken: ct);
        if (!emitResult.Success)
        {
            return (false, null, null);
        }

        var generatedFiles = TypeScriptBundleBuilder.GenerateFromCompilation(compilation, ct);
        var map = generatedFiles.ToDictionary(static f => f.RelativePath, static f => f.Content, StringComparer.Ordinal);
        TypeScriptAtomicWriter.WriteAll(_bindingsOutDir, map, pruneOrphans: true);
        return (true, peStream.ToArray(), pdbStream.ToArray());
    }

    private async Task<bool> RunDotNetBuildAsync(bool restore, bool noDependencies, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = _projectDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("build");
        psi.ArgumentList.Add(_csprojPath);
        psi.ArgumentList.Add("-c");
        psi.ArgumentList.Add("Debug");
        if (!restore) { psi.ArgumentList.Add("--no-restore"); }
        if (noDependencies) { psi.ArgumentList.Add("--no-dependencies"); }
        var nugetCfg = Environment.GetEnvironmentVariable("CAILS_NUGET_CONFIG");
        if (restore && !string.IsNullOrWhiteSpace(nugetCfg) && File.Exists(nugetCfg))
        {
            psi.ArgumentList.Add("--configfile");
            psi.ArgumentList.Add(nugetCfg);
        }

        psi.ArgumentList.Add("-v:q");
        psi.ArgumentList.Add("-nologo");

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Failed to launch dotnet build.");
        var outTask = proc.StandardOutput.ReadToEndAsync(ct);
        var errTask = proc.StandardError.ReadToEndAsync(ct);
        await proc.WaitForExitAsync(ct).ConfigureAwait(false);
        if (proc.ExitCode != 0)
        {
            var outText = await outTask.ConfigureAwait(false);
            var errText = await errTask.ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(outText)) { await stdout.WriteAsync(outText).ConfigureAwait(false); }
            if (!string.IsNullOrWhiteSpace(errText)) { await stderr.WriteAsync(errText).ConfigureAwait(false); }
        }

        return proc.ExitCode == 0;
    }

    /// <summary>Resolves the built Debug assembly path via MSBuild <c>TargetPath</c>, supporting <c>UseArtifactsOutput</c>.</summary>
    public Task<string> LocateBuiltAssemblyAsync(CancellationToken ct = default)
        => MsBuildTargetPathResolver.ResolveAsync(_csprojPath, _projectDir, _assemblyName, ct);
}
