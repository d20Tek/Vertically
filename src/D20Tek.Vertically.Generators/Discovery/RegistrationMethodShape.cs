using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace D20Tek.Vertically.Generators.Discovery;

/// <summary>
/// The rules <c>[RegisterSlices]</c> and <c>[RegisterBehavior]</c> methods share: a static, non-generic
/// partial method with no body that takes one builder and returns it.
/// </summary>
internal static class RegistrationMethodShape
{
    private const string FallbackLambdaParameterName = "generated";

    /// <summary>
    /// Why the generator can't implement the method, or <see langword="null"/> when it can. An
    /// implementation this generator wrote doesn't count, because the analyzer sees it.
    /// </summary>
    /// <param name="method">The attributed method.</param>
    /// <param name="builderName">The builder interface in <c>D20Tek.Vertically.Registration</c> it must take and return.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    public static string? GetProblem(IMethodSymbol method, string builderName, CancellationToken cancellationToken)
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
            !VerticallySymbols.IsRegistrationType(method.Parameters[0].Type, builderName))
        {
            return $"it must take a single {builderName} parameter";
        }

        if (!SymbolEqualityComparer.Default.Equals(method.ReturnType, method.Parameters[0].Type))
        {
            return $"it must return {builderName}";
        }

        if (TypeDeclarations.IsInGenericContext(method.ContainingType)) return "its containing types can't be generic";

        return TypeDeclarations.FindNonPartial(method.ContainingType, cancellationToken) is { } container
            ? $"its containing type '{container.Name}' must be partial"
            : null;
    }

    /// <summary>The signature to emit, without attributes, and the escaped builder parameter name.</summary>
    public static (string Signature, string ParameterName) GetSignature(IMethodSymbol method, MethodDeclarationSyntax declaration)
    {
        var parameter = method.Parameters[0];
        var parameterName = "@" + parameter.Name;
        var signature =
            $"{declaration.Modifiers} {method.ReturnType.ToDisplayString(VerticallySymbols.TypeNameFormat)} " +
            $"{TypeDeclarations.EscapeIdentifier(method.Name)}({(method.IsExtensionMethod ? "this " : string.Empty)}" +
            $"{parameter.Type.ToDisplayString(VerticallySymbols.TypeNameFormat)} {parameterName})";
        return (signature, parameterName);
    }

    /// <summary>A callback parameter name that doesn't clash with the builder parameter.</summary>
    public static string GetLambdaParameterName(IMethodSymbol method, string preferred) =>
        method.Parameters[0].Name == preferred ? FallbackLambdaParameterName : preferred;
}
