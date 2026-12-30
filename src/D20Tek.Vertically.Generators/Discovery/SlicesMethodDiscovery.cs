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
    /// wrong. A wrong shape produces no implementation, so the compiler reports the partial method.
    /// </summary>
    public static SlicesMethod? Describe(GeneratorAttributeSyntaxContext context, CancellationToken cancellationToken)
    {
        if (context.TargetSymbol is not IMethodSymbol method ||
            context.TargetNode is not MethodDeclarationSyntax declaration ||
            !HasValidShape(method) ||
            TypeDeclarations.IsInGenericContext(method.ContainingType) ||
            !TypeDeclarations.AreAllPartial(method.ContainingType, cancellationToken))
        {
            return null;
        }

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

    private static bool HasValidShape(IMethodSymbol method) =>
        method is { IsPartialDefinition: true, PartialImplementationPart: null, IsStatic: true, IsGenericMethod: false } &&
        method.Parameters.Length == 1 &&
        method.Parameters[0].RefKind == RefKind.None &&
        VerticallySymbols.IsRegistrationType(method.Parameters[0].Type, "IVerticallyBuilder") &&
        SymbolEqualityComparer.Default.Equals(method.ReturnType, method.Parameters[0].Type);

    // The attribute allows one use per method, so there is exactly one AttributeData.
    private static string? GetNamespaceFilter(AttributeData attribute) =>
        attribute.NamedArguments.FirstOrDefault(static a => a.Key == "Namespace").Value.Value as string;
}
