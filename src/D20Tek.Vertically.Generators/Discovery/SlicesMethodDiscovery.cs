using D20Tek.Vertically.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace D20Tek.Vertically.Generators.Discovery;

/// <summary>Turns <c>[RegisterSlices]</c> method declarations into <see cref="SlicesMethod"/> models.</summary>
internal static class SlicesMethodDiscovery
{
    private const string DefaultLambdaParameterName = "handlers";
    private const string FallbackLambdaParameterName = "generated";

    /// <summary>
    /// Describes a <c>[RegisterSlices]</c> method, or returns <see langword="null"/> when its shape is
    /// wrong. A wrong shape produces no implementation, and VERT007 says why.
    /// </summary>
    public static SlicesMethod? Describe(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        // The pipeline's predicate only lets method declarations through.
        var method = (IMethodSymbol)context.TargetSymbol;
        var declaration = (MethodDeclarationSyntax)context.TargetNode;
        if (GetShapeProblem(method, cancellationToken) is not null) return null;

        var parameter = method.Parameters[0];
        var parameterName = "@" + parameter.Name;
        var signature =
            $"{declaration.Modifiers} {method.ReturnType.ToDisplayString(VerticallySymbols.TypeNameFormat)} " +
            $"{TypeDeclarations.EscapeIdentifier(method.Name)}({(method.IsExtensionMethod ? "this " : string.Empty)}" +
            $"{parameter.Type.ToDisplayString(VerticallySymbols.TypeNameFormat)} {parameterName})";

        return new SlicesMethod(
            TypeDeclarations.GetHintName(method.ContainingType, method.Name),
            TypeDeclarations.GetNamespace(method.ContainingType),
            TypeDeclarations.GetDeclarations(method.ContainingType),
            signature,
            parameterName,
            parameter.Name == DefaultLambdaParameterName ? FallbackLambdaParameterName : DefaultLambdaParameterName,
            GetNamespaceFilter(context.Attributes[0]));
    }

    /// <summary>
    /// Why the generator can't implement the method, or <see langword="null"/> when it can. An
    /// implementation this generator wrote doesn't count, because the analyzer sees it.
    /// </summary>
    public static string? GetShapeProblem(IMethodSymbol method, CancellationToken cancellationToken)
    {
        if (!method.IsPartialDefinition)
        {
            return "it must be a partial method with no body";
        }

        if (method.PartialImplementationPart is { } implementation && !VerticallySymbols.IsGeneratedByVertically(implementation))
        {
            return "it already has an implementation";
        }

        if (!method.IsStatic) return "it must be static";
        if (method.IsGenericMethod) return "it can't be generic";

        if (method.Parameters.Length != 1 ||
            method.Parameters[0].RefKind != RefKind.None ||
            !VerticallySymbols.IsRegistrationType(method.Parameters[0].Type, "IVerticallyBuilder"))
        {
            return "it must take a single IVerticallyBuilder parameter";
        }

        if (!SymbolEqualityComparer.Default.Equals(method.ReturnType, method.Parameters[0].Type))
        {
            return "it must return IVerticallyBuilder";
        }

        if (TypeDeclarations.IsInGenericContext(method.ContainingType)) return "its containing types can't be generic";

        return TypeDeclarations.FindNonPartial(method.ContainingType, cancellationToken) is { } container
            ? $"its containing type '{container.Name}' must be partial"
            : null;
    }

    /// <summary>The method's <c>Namespace</c> filter, or <see langword="null"/> when it has none.</summary>
    public static string? GetNamespaceFilter(AttributeData attribute) =>
        attribute.NamedArguments.FirstOrDefault(static a => a.Key == "Namespace").Value.Value as string;

    /// <summary>A type in <paramref name="ns"/> belongs to a method with this filter.</summary>
    public static bool IsInScope(string ns, string? namespaceFilter) =>
        namespaceFilter is null ||
        ns == namespaceFilter ||
        ns.StartsWith(namespaceFilter + ".", StringComparison.Ordinal);
}
