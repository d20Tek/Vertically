using D20Tek.Vertically.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace D20Tek.Vertically.Generators.Discovery;

/// <summary>Turns <c>[RegisterSlices]</c> method declarations into <see cref="SlicesMethod"/> models.</summary>
internal static class SlicesMethodDiscovery
{
    private const string BuilderName = "IVerticallyBuilder";

    /// <summary>
    /// Describes a <c>[RegisterSlices]</c> method, or returns <see langword="null"/> when its shape is
    /// wrong. A wrong shape produces no implementation, and VERT007 says why.
    /// </summary>
    public static SlicesMethod? Describe(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        // The pipeline's predicate only lets method declarations through.
        var method = (IMethodSymbol)context.TargetSymbol;
        if (GetShapeProblem(method, cancellationToken) is not null) return null;

        var (signature, parameterName) = RegistrationMethodShape.GetSignature(method, (MethodDeclarationSyntax)context.TargetNode);
        return new SlicesMethod(
            TypeDeclarations.GetHintName(method.ContainingType, method.Name),
            TypeDeclarations.GetNamespace(method.ContainingType),
            TypeDeclarations.GetDeclarations(method.ContainingType),
            signature,
            parameterName,
            RegistrationMethodShape.GetLambdaParameterName(method, "handlers"),
            GetNamespaceFilter(context.Attributes[0]));
    }

    /// <summary>Why the generator can't implement the method, or <see langword="null"/> when it can.</summary>
    public static string? GetShapeProblem(IMethodSymbol method, CancellationToken cancellationToken) =>
        RegistrationMethodShape.GetProblem(method, BuilderName, cancellationToken);

    /// <summary>The method's <c>Namespace</c> filter, or <see langword="null"/> when it has none.</summary>
    public static string? GetNamespaceFilter(AttributeData attribute) =>
        attribute.NamedArguments.FirstOrDefault(static a => a.Key == "Namespace").Value.Value as string;

    /// <summary>A type in <paramref name="ns"/> belongs to a method with this filter.</summary>
    public static bool IsInScope(string ns, string? namespaceFilter) =>
        namespaceFilter is null ||
        ns == namespaceFilter ||
        ns.StartsWith(namespaceFilter + ".", StringComparison.Ordinal);
}
