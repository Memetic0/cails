using Cails.Generators.Analysis;
using Cails.Generators.Models;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Emission;

/// <summary>
/// Pure deterministic TypeScript binding bundle generator producing <c>models.ts</c>, <c>errors.ts</c>,
/// <c>events.ts</c>, per-service proxies, and <c>index.ts</c>.
/// </summary>
public static class TypeScriptBundleBuilder
{
    /// <summary>
    /// Extracts all Cails services, DTOs, error contracts, and event contracts from <paramref name="compilation"/>
    /// and emits the deterministic set of TypeScript files in memory.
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

    internal static EquatableArray<GeneratedFileModel> Build(CombinedGenerationModel model)
    {
        var dtoByKey = new SortedDictionary<string, DtoTypeModel>(StringComparer.Ordinal);
        foreach (var svc in model.Services)
        {
            foreach (var dto in svc.Dtos) { dtoByKey[dto.Key] = dto; }
        }

        foreach (var err in model.Errors)
        {
            foreach (var dto in err.Dtos) { dtoByKey[dto.Key] = dto; }
        }

        foreach (var ev in model.Events)
        {
            foreach (var dto in ev.Dtos) { dtoByKey[dto.Key] = dto; }
        }

        var sortedDtos = dtoByKey.Values
            .OrderBy(d => d.TsName, StringComparer.Ordinal)
            .ThenBy(d => d.Key, StringComparer.Ordinal)
            .ToList();

        var files = new List<GeneratedFileModel>
        {
            new("models.ts", TypeScriptModelsEmitter.Emit(sortedDtos)),
            new("errors.ts", TypeScriptErrorsAndEventsEmitter.EmitErrors(model.Errors)),
            new("events.ts", TypeScriptErrorsAndEventsEmitter.EmitEvents(model.Events)),
            new("index.ts", TypeScriptErrorsAndEventsEmitter.EmitBarrelIndex(model.Services)),
        };

        foreach (var svc in model.Services.OrderBy(s => s.ServiceName, StringComparer.Ordinal))
        {
            files.Add(new GeneratedFileModel($"{svc.ServiceName}.ts", TypeScriptServiceEmitter.Emit(svc)));
        }

        files.Sort((a, b) => string.CompareOrdinal(a.RelativePath, b.RelativePath));
        return new EquatableArray<GeneratedFileModel>(files.ToArray());
    }
}
