using D20Tek.Vertically.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace D20Tek.Vertically.Generators.Discovery;

/// <summary>Turns class declarations into <see cref="SliceType"/> models.</summary>
internal static class SliceTypeDiscovery
{
    /// <summary>
    /// Cheap syntax check: a class or record class whose own base list spells one of the contract
    /// names. Classes that only inherit a contract are not found (design section 3.5).
    /// </summary>
    public static bool IsCandidate(SyntaxNode node) =>
        IsClassDeclaration(node, out var bases) && NamesAny(bases, VerticallySymbols.ContractNames);

    /// <summary>The node declares a class or record class with a base list.</summary>
    public static bool IsClassDeclaration(SyntaxNode node, out BaseListSyntax bases)
    {
        bases = null!;
        if (node is ClassDeclarationSyntax { BaseList: { } classBases })
        {
            bases = classBases;
            return true;
        }

        if (node is RecordDeclarationSyntax { BaseList: { } recordBases } record &&
            !record.ClassOrStructKeyword.IsKind(SyntaxKind.StructKeyword))
        {
            bases = recordBases;
            return true;
        }

        return false;
    }

    /// <summary>Some base type in the list is written with one of <paramref name="names"/> as its simple name.</summary>
    public static bool NamesAny(BaseListSyntax bases, string[] names)
    {
        foreach (var baseType in bases.Types)
        {
            var name = baseType.Type switch
            {
                QualifiedNameSyntax qualified => qualified.Right,
                AliasQualifiedNameSyntax aliased => aliased.Name,
                SimpleNameSyntax simple => simple,
                _ => null,
            };

            if (name is not null && Array.IndexOf(names, name.Identifier.ValueText) >= 0) return true;
        }

        return false;
    }

    public static SliceType? Describe(GeneratorSyntaxContext context, CancellationToken cancellationToken) =>
        Describe((INamedTypeSymbol)context.SemanticModel.GetDeclaredSymbol(context.Node, cancellationToken)!);

    /// <summary>
    /// Describes a type the generator can register, or returns <see langword="null"/> when the type
    /// is not a concrete slice type, is excluded, or can't be named or created from generated code.
    /// </summary>
    public static SliceType? Describe(INamedTypeSymbol type)
    {
        if (!VerticallySymbols.IsConcreteClass(type) || VerticallySymbols.IsExcluded(type)) return null;

        var isFeature = VerticallySymbols.IsFeature(type);
        var isValidator = VerticallySymbols.IsValidator(type);
        var handlers = GetHandlerInterfaces(type);
        if (!isFeature && !isValidator && handlers.Count == 0) return null;

        if (!VerticallySymbols.IsReferenceable(type)) return null;
        if (handlers.Any(static h => !h.TypeArguments.All(VerticallySymbols.IsReferenceable))) return null;
        if (isFeature && !HasPublicParameterlessConstructor(type)) return null;

        return new SliceType(
            type.ToDisplayString(VerticallySymbols.TypeNameFormat),
            TypeDeclarations.GetNamespace(type),
            isFeature,
            isValidator,
            IsOwnedByFeature(type),
            DescribeContracts(handlers));
    }

    /// <summary>The closed command and query handler interfaces the type implements.</summary>
    public static List<INamedTypeSymbol> GetHandlerInterfaces(INamedTypeSymbol type) =>
        [.. type.AllInterfaces.Where(static i =>
            VerticallySymbols.IsCoreType(i, "ICommandHandler`2") || VerticallySymbols.IsCoreType(i, "IQueryHandler`2"))];

    /// <summary>Describes handler interfaces as sorted contracts: commands first, then by type name.</summary>
    public static EquatableArray<HandlerContract> DescribeContracts(IEnumerable<INamedTypeSymbol> handlers) =>
        new([.. handlers
            .Select(static h => new HandlerContract(
                VerticallySymbols.IsCoreType(h, "ICommandHandler`2") ? HandlerKind.Command : HandlerKind.Query,
                h.TypeArguments[0].ToDisplayString(VerticallySymbols.TypeNameFormat),
                h.TypeArguments[1].ToDisplayString(VerticallySymbols.TypeNameFormat)))
            .OrderBy(static c => c.Kind)
            .ThenBy(static c => c.RequestType, StringComparer.Ordinal)
            .ThenBy(static c => c.ResultType, StringComparer.Ordinal)]);

    private static bool HasPublicParameterlessConstructor(INamedTypeSymbol type) =>
        type.InstanceConstructors.Any(static c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public);

    // Matches the scan, which skips types nested inside any concrete feature it runs.
    private static bool IsOwnedByFeature(INamedTypeSymbol type)
    {
        for (var current = type.ContainingType; current is not null; current = current.ContainingType)
        {
            if (VerticallySymbols.IsConcreteClass(current) && VerticallySymbols.IsFeature(current)) return true;
        }

        return false;
    }
}
