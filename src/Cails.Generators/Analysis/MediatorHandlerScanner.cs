using Cails.Generators.Models;
using Cails.Generators.Models.Types;
using Microsoft.CodeAnalysis;

namespace Cails.Generators.Analysis;

internal static class MediatorHandlerScanner
{
    private static readonly SymbolDisplayFormat GlobalFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .WithMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.None);

    public static EquatableArray<MediatorHandlerModel> ExtractFromType(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || type.IsAbstract || type.IsGenericType
            || type.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal))
        {
            return EquatableArray<MediatorHandlerModel>.Empty;
        }

        var handlerType = type.ToDisplayString(GlobalFormat);
        var found = new List<MediatorHandlerModel>();

        foreach (var iface in type.AllInterfaces)
        {
            var origMeta = iface.OriginalDefinition.ContainingNamespace.ToDisplayString() + "." + iface.OriginalDefinition.MetadataName;
            if (string.Equals(origMeta, WellKnownMetadataNames.IRequestHandlerOf2, StringComparison.Ordinal) && iface.TypeArguments.Length == 2)
            {
                found.Add(new MediatorHandlerModel(
                    MediatorHandlerKind.Request,
                    handlerType,
                    iface.TypeArguments[0].ToDisplayString(GlobalFormat),
                    iface.TypeArguments[1].ToDisplayString(GlobalFormat)));
            }
            else if (string.Equals(origMeta, WellKnownMetadataNames.IStreamRequestHandlerOf2, StringComparison.Ordinal) && iface.TypeArguments.Length == 2)
            {
                found.Add(new MediatorHandlerModel(
                    MediatorHandlerKind.Stream,
                    handlerType,
                    iface.TypeArguments[0].ToDisplayString(GlobalFormat),
                    iface.TypeArguments[1].ToDisplayString(GlobalFormat)));
            }
            else if (string.Equals(origMeta, WellKnownMetadataNames.INotificationHandlerOf1, StringComparison.Ordinal) && iface.TypeArguments.Length == 1)
            {
                found.Add(new MediatorHandlerModel(
                    MediatorHandlerKind.Notification,
                    handlerType,
                    iface.TypeArguments[0].ToDisplayString(GlobalFormat),
                    string.Empty));
            }
        }

        return found.Count == 0 ? EquatableArray<MediatorHandlerModel>.Empty : new EquatableArray<MediatorHandlerModel>(found.ToArray());
    }

    public static bool ImplementsINotification(INamedTypeSymbol type)
        => type.AllInterfaces.Any(i => string.Equals(
            i.ContainingNamespace.ToDisplayString() + "." + i.MetadataName,
            WellKnownMetadataNames.INotification,
            StringComparison.Ordinal));

    public static int? TryGetExplicitFieldTag(ISymbol symbol)
    {
        var attrs = symbol.GetAttributes();
        if (attrs.IsEmpty) { return null; }
        var attr = attrs.FirstOrDefault(a =>
            a.AttributeClass?.Name == "CailsFieldAttribute"
            && string.Equals(a.AttributeClass.ToDisplayString(), WellKnownMetadataNames.CailsFieldAttribute, StringComparison.Ordinal));
        return attr is not null && attr.ConstructorArguments.Length > 0 && attr.ConstructorArguments[0].Value is int tag && tag >= 1
            ? tag
            : null;
    }
}
