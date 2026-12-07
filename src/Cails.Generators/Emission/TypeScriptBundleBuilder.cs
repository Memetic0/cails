using Cails.Generators.Analysis;
using Cails.Generators.Models;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Emission;

/// <summary>
/// Pure deterministic TypeScript + Protobuf schema binding bundle generator producing <c>models.ts</c>,
/// <c>codecs.ts</c>, <c>errors.ts</c>, <c>events.ts</c>, <c>schema.proto</c>, per-service gRPC proxies, and <c>index.ts</c>.
/// </summary>
public static class TypeScriptBundleBuilder
{
    /// <summary>
    /// Extracts all Cails services, DTOs, error contracts, and event contracts from <paramref name="compilation"/>
    /// and emits the deterministic set of TypeScript and <c>.proto</c> files in memory.
    /// </summary>
    public static IReadOnlyList<GeneratedFileModel> GenerateFromCompilation(Compilation compilation, CancellationToken ct = default)
    {
        if (compilation is null)
        {
            throw new ArgumentNullException(nameof(compilation));
        }

        var combined = ContractScanner.ScanFullCompilation(compilation, ct);
        return Build(combined);
    }

    internal static EquatableArray<GeneratedFileModel> Build(
        CombinedGenerationModel model,
        SortedDictionary<string, StjTypeDescriptorModel>? descs = null)
    {
        var (resolved, _) = DtoCollisionResolver.Resolve(model);
        var dtoByKey = new SortedDictionary<string, DtoTypeModel>(StringComparer.Ordinal);
        foreach (var svc in resolved.Services) { foreach (var dto in svc.Dtos) { dtoByKey[dto.Key] = dto; } }
        foreach (var err in resolved.Errors) { foreach (var dto in err.Dtos) { dtoByKey[dto.Key] = dto; } }
        foreach (var ev in resolved.Events) { foreach (var dto in ev.Dtos) { dtoByKey[dto.Key] = dto; } }

        var sortedDtos = dtoByKey.Values
            .OrderBy(d => d.TsName, StringComparer.Ordinal)
            .ThenBy(d => d.Key, StringComparer.Ordinal)
            .ToList();

        descs ??= CSharpProtoCodecEmitter.CollectAllDescriptors(resolved);
        var files = new List<GeneratedFileModel>
        {
            new("models.ts", TypeScriptModelsEmitter.Emit(sortedDtos)),
            new("codecs.ts", TypeScriptProtoCodecEmitter.Emit(resolved, descs)),
            new("errors.ts", TypeScriptErrorsAndEventsEmitter.EmitErrors(resolved.Errors, descs)),
            new("events.ts", TypeScriptErrorsAndEventsEmitter.EmitEvents(resolved.Events, descs)),
            new("index.ts", TypeScriptErrorsAndEventsEmitter.EmitBarrelIndex(resolved.Services)),
            new("schema.proto", ProtoSchemaEmitter.Emit(resolved, descs)),
        };

        foreach (var svc in resolved.Services.OrderBy(s => s.ServiceName, StringComparer.Ordinal))
        {
            files.Add(new GeneratedFileModel($"{svc.ServiceName}.ts", TypeScriptServiceEmitter.Emit(svc)));
        }

        files.Sort((a, b) => string.CompareOrdinal(a.RelativePath, b.RelativePath));
        return new EquatableArray<GeneratedFileModel>(files.ToArray());
    }
}
