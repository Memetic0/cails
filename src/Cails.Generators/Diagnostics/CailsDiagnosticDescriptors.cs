using Microsoft.CodeAnalysis;

namespace Cails.Generators.Diagnostics;

internal static class CailsDiagnosticDescriptors
{
    public const string Category = "Cails.Bindings";

    public static readonly DiagnosticDescriptor UnsupportedType = new(
        id: "CAILS001",
        title: "Unsupported Cails bridge type",
        messageFormat: "Type '{0}' is not supported on Cails service method '{1}.{2}'",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Cails service parameters and return types must be JSON-serializable primitives, DTOs, enums, byte buffers, or supported collections.");

    public static readonly DiagnosticDescriptor OverloadCollision = new(
        id: "CAILS002",
        title: "Cails service method name collision",
        messageFormat: "Exposed method name '{0}' is duplicated on Cails service '{1}'; apply [CailsMethod(\"...\")] with a unique name or [CailsIgnore]",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "JavaScript does not support method overloading by signature; each exposed method on a Cails service must have a unique wire name.");

    public static readonly DiagnosticDescriptor StreamingOrBlockingWarning = new(
        id: "CAILS003",
        title: "Missing CancellationToken or blocking call on Cails service method",
        messageFormat: "Cails service method '{0}.{1}' {2}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "IAsyncEnumerable<T> streaming methods should accept a trailing CancellationToken, and synchronous methods should avoid blocking calls.");

    public static readonly DiagnosticDescriptor CancellationTokenPosition = new(
        id: "CAILS004",
        title: "CancellationToken must be trailing",
        messageFormat: "CancellationToken parameter '{0}' on '{1}.{2}' must appear after all wire-serialized parameters",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Place CancellationToken as the trailing parameter so generated TypeScript bindings map positional arguments cleanly.");

    public static DiagnosticDescriptor Resolve(string id) => id switch
    {
        "CAILS001" => UnsupportedType,
        "CAILS002" => OverloadCollision,
        "CAILS003" => StreamingOrBlockingWarning,
        "CAILS004" => CancellationTokenPosition,
        _ => UnsupportedType,
    };
}
