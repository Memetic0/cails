using System.Runtime.CompilerServices;
using Cails.Generators.Models;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Analysis;

internal static class ReferencedAssemblyScanner
{
    private static readonly ConditionalWeakTable<MetadataReference, ReferencedContractsModel> Cache = new();

    public static ReferencedContractsModel Scan(Compilation compilation, CancellationToken ct)
    {
        var errors = new List<ErrorContractModel>();
        var events = new List<EventContractModel>();
        var seenErrors = new HashSet<string>(StringComparer.Ordinal);
        var seenEvents = new HashSet<string>(StringComparer.Ordinal);

        foreach (var reference in compilation.References)
        {
            ct.ThrowIfCancellationRequested();
            var simpleName = ExtractReferenceSimpleName(reference.Display);
            if (!string.IsNullOrEmpty(simpleName) && IsSkippedFrameworkAssembly(simpleName))
            {
                continue;
            }

            if (!Cache.TryGetValue(reference, out var cached))
            {
                cached = InspectReference(compilation, reference, ct);
                try { Cache.Add(reference, cached); } catch (ArgumentException) { }
            }

            foreach (var err in cached.Errors) { if (seenErrors.Add(err.Code)) { errors.Add(err); } }
            foreach (var ev in cached.Events) { if (seenEvents.Add(ev.EventName)) { events.Add(ev); } }
        }

        if (errors.Count == 0 && events.Count == 0)
        {
            return ReferencedContractsModel.Empty;
        }

        errors.Sort((a, b) => string.CompareOrdinal(a.Code, b.Code));
        events.Sort((a, b) => string.CompareOrdinal(a.EventName, b.EventName));
        return new ReferencedContractsModel(
            new EquatableArray<ErrorContractModel>(errors.ToArray()),
            new EquatableArray<EventContractModel>(events.ToArray()));
    }

    private static ReferencedContractsModel InspectReference(Compilation compilation, MetadataReference reference, CancellationToken ct)
    {
        if (compilation.GetAssemblyOrModuleSymbol(reference) is not IAssemblySymbol refAsm)
        {
            return ReferencedContractsModel.Empty;
        }

        if (IsSkippedFrameworkAssembly(refAsm.Name) || !ReferencesCailsCore(refAsm))
        {
            return ReferencedContractsModel.Empty;
        }

        var errors = new List<ErrorContractModel>();
        var events = new List<EventContractModel>();
        var seenErrors = new HashSet<string>(StringComparer.Ordinal);
        var seenEvents = new HashSet<string>(StringComparer.Ordinal);
        ScanNamespace(refAsm.GlobalNamespace, errors, events, seenErrors, seenEvents, ct);
        return errors.Count == 0 && events.Count == 0
            ? ReferencedContractsModel.Empty
            : new ReferencedContractsModel(
                new EquatableArray<ErrorContractModel>(errors.ToArray()),
                new EquatableArray<EventContractModel>(events.ToArray()));
    }

    private static void ScanNamespace(
        INamespaceSymbol ns,
        List<ErrorContractModel> errors,
        List<EventContractModel> events,
        HashSet<string> seenErrors,
        HashSet<string> seenEvents,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        foreach (var type in ns.GetTypeMembers())
        {
            if (ContractScanner.ExtractError(type) is { } err && seenErrors.Add(err.Code)) { errors.Add(err); }
            if (ContractScanner.ExtractEvent(type) is { } ev && seenEvents.Add(ev.EventName)) { events.Add(ev); }
            foreach (var nested in type.GetTypeMembers())
            {
                if (ContractScanner.ExtractError(nested) is { } nerr && seenErrors.Add(nerr.Code)) { errors.Add(nerr); }
                if (ContractScanner.ExtractEvent(nested) is { } nev && seenEvents.Add(nev.EventName)) { events.Add(nev); }
            }
        }

        foreach (var child in ns.GetNamespaceMembers())
        {
            ScanNamespace(child, errors, events, seenErrors, seenEvents, ct);
        }
    }

    private static string ExtractReferenceSimpleName(string? display)
    {
        if (string.IsNullOrWhiteSpace(display)) { return string.Empty; }
        var sep = Math.Max(display!.LastIndexOf('/'), display.LastIndexOf('\\'));
        var file = sep >= 0 ? display.Substring(sep + 1) : display;
        return file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? file.Substring(0, file.Length - 4) : file;
    }

    private static bool ReferencesCailsCore(IAssemblySymbol assembly)
        => assembly.Modules.Any(m => m.ReferencedAssemblies.Any(r => string.Equals(r.Name, "Cails.Core", StringComparison.Ordinal)));

    private static bool IsSkippedFrameworkAssembly(string name)
        => name.StartsWith("System.", StringComparison.Ordinal)
            || string.Equals(name, "System", StringComparison.Ordinal)
            || name.StartsWith("Microsoft.", StringComparison.Ordinal)
            || name is "mscorlib" or "netstandard" or "Cails.Core" or "Cails.Assets"
                or "Verify" or "DiffEngine" or "EmptyFiles" or "Argon" or "testhost"
            || name.StartsWith("Cails.Platform.", StringComparison.Ordinal)
            || name.StartsWith("xunit.", StringComparison.Ordinal)
            || name.StartsWith("Verify.", StringComparison.Ordinal)
            || name.StartsWith("DiffEngine.", StringComparison.Ordinal)
            || name.StartsWith("EmptyFiles.", StringComparison.Ordinal)
            || name.StartsWith("Argon.", StringComparison.Ordinal);
}
