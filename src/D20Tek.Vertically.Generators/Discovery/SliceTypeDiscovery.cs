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
        if (!IsSliceType(type, out var isFeature, out var isValidator, out var handlers) ||
            GetReferenceProblem(type, handlers) != ReferenceProblem.None ||
            (isFeature && !HasPublicParameterlessConstructor(type)))
        {
            return null;
        }

        return new SliceType(
            type.ToDisplayString(VerticallySymbols.TypeNameFormat),
            TypeDeclarations.GetNamespace(type),
            isFeature,
            isValidator,
            IsOwnedByFeature(type),
            DescribeContracts(handlers));
    }

    /// <summary>
    /// The type is what assembly scanning registers: a concrete, non-excluded feature, handler, or
    /// validator, whether or not generated code can name it.
    /// </summary>
    public static bool IsSliceType(
        INamedTypeSymbol type,
        out bool isFeature,
        out bool isValidator,
        out List<INamedTypeSymbol> handlers)
    {
        isFeature = false;
        isValidator = false;
        handlers = [];
        if (!VerticallySymbols.IsConcreteClass(type) || VerticallySymbols.IsExcluded(type)) return false;

        isFeature = VerticallySymbols.IsFeature(type);
        isValidator = VerticallySymbols.IsValidator(type);
        handlers = GetHandlerInterfaces(type);
        return isFeature || isValidator || handlers.Count > 0;
    }

    /// <summary>The worst problem naming the type, or a type its handler contracts name, from generated code.</summary>
    public static ReferenceProblem GetReferenceProblem(INamedTypeSymbol type, List<INamedTypeSymbol> handlers) =>
        VerticallySymbols.Worst(VerticallySymbols.GetReferenceProblem(type), GetContractProblem(handlers));

    /// <summary>
    /// The worst problem naming the request and result types of the handler contracts from generated
    /// code. A generated behavior map names only these, not the handler.
    /// </summary>
    public static ReferenceProblem GetContractProblem(IEnumerable<INamedTypeSymbol> handlers) =>
        handlers
            .SelectMany(static h => h.TypeArguments)
            .Aggregate(
                ReferenceProblem.None,
                static (problem, argument) => VerticallySymbols.Worst(problem, VerticallySymbols.GetReferenceProblem(argument)));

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

    /// <summary>Vertically creates features with <c>new()</c>, so they need this constructor (VERT004).</summary>
    public static bool HasPublicParameterlessConstructor(INamedTypeSymbol type) =>
        type.InstanceConstructors.Any(static c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public);

    /// <summary>
    /// The type is nested in a concrete feature, which registers it. Matches the scan, which skips
    /// such types.
    /// </summary>
    public static bool IsOwnedByFeature(INamedTypeSymbol type)
    {
        for (var current = type.ContainingType; current is not null; current = current.ContainingType)
        {
            if (VerticallySymbols.IsConcreteClass(current) && VerticallySymbols.IsFeature(current)) return true;
        }

        return false;
    }
}
