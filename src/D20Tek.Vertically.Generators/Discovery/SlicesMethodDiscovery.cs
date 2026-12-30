using D20Tek.Vertically.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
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
            !HasPartialContainers(method.ContainingType, cancellationToken))
        {
            return null;
        }

        var parameter = method.Parameters[0];
        var parameterName = "@" + parameter.Name;
        var signature =
            $"{declaration.Modifiers} {method.ReturnType.ToDisplayString(VerticallySymbols.TypeNameFormat)} " +
            $"{EscapeIdentifier(method.Name)}({(method.IsExtensionMethod ? "this " : string.Empty)}" +
            $"{parameter.Type.ToDisplayString(VerticallySymbols.TypeNameFormat)} {parameterName})";

        return new SlicesMethod(
            GetHintName(method),
            GetNamespace(method.ContainingType),
            GetContainingTypeDeclarations(method.ContainingType),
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

    private static bool HasPartialContainers(INamedTypeSymbol? type, CancellationToken cancellationToken)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.TypeParameters.Length > 0) return false;

            // A type that declares a method is always declared by a TypeDeclarationSyntax.
            foreach (var reference in current.DeclaringSyntaxReferences)
            {
                var typeDeclaration = (TypeDeclarationSyntax)reference.GetSyntax(cancellationToken);
                if (!typeDeclaration.Modifiers.Any(SyntaxKind.PartialKeyword)) return false;
            }
        }

        return true;
    }

    private static EquatableArray<string> GetContainingTypeDeclarations(INamedTypeSymbol type)
    {
        var declarations = new List<string>();
        for (var current = type; current is not null; current = current.ContainingType)
        {
            var kind = (current.IsRecord, current.TypeKind) switch
            {
                (true, TypeKind.Struct) => "record struct",
                (true, _) => "record",
                (false, TypeKind.Struct) => "struct",
                (false, TypeKind.Interface) => "interface",
                _ => "class",
            };

            declarations.Add($"partial {kind} {EscapeIdentifier(current.Name)}");
        }

        declarations.Reverse();
        return new([.. declarations]);
    }

    private static string GetHintName(IMethodSymbol method)
    {
        var names = new List<string> { method.Name };
        for (var current = method.ContainingType; current is not null; current = current.ContainingType)
        {
            names.Add(current.Name);
        }

        var ns = GetNamespace(method.ContainingType);
        if (ns.Length > 0) names.Add(ns);

        names.Reverse();
        return string.Join(".", names) + ".g.cs";
    }

    private static string GetNamespace(INamedTypeSymbol type) =>
        type.ContainingNamespace.IsGlobalNamespace ? string.Empty : type.ContainingNamespace.ToDisplayString();

    // The attribute allows one use per method, so there is exactly one AttributeData.
    private static string? GetNamespaceFilter(AttributeData attribute) =>
        attribute.NamedArguments.FirstOrDefault(static a => a.Key == "Namespace").Value.Value as string;

    private static string EscapeIdentifier(string name) =>
        SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;
}
