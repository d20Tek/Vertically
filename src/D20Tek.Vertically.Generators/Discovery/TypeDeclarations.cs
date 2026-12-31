using D20Tek.Vertically.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace D20Tek.Vertically.Generators.Discovery;

/// <summary>Describes the partial type declarations a generated member is written into.</summary>
internal static class TypeDeclarations
{
    /// <summary>
    /// The type, or the innermost containing type, that has a declaration without the <c>partial</c>
    /// modifier, or <see langword="null"/> when every declaration is partial.
    /// </summary>
    public static INamedTypeSymbol? FindNonPartial(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            // A type that declares a member is always declared by a TypeDeclarationSyntax.
            foreach (var reference in current.DeclaringSyntaxReferences)
            {
                var typeDeclaration = (TypeDeclarationSyntax)reference.GetSyntax(cancellationToken);
                if (!typeDeclaration.Modifiers.Any(SyntaxKind.PartialKeyword)) return current;
            }
        }

        return null;
    }

    /// <summary>The type or one of its containing types has type parameters.</summary>
    public static bool IsInGenericContext(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.TypeParameters.Length > 0) return true;
        }

        return false;
    }

    /// <summary>
    /// The partial declarations of the type and its containing types, outermost first, for example
    /// <c>partial record struct Inner&lt;T&gt;</c>.
    /// </summary>
    public static EquatableArray<string> GetDeclarations(INamedTypeSymbol type)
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

            var typeParameters = current.TypeParameters.Length == 0
                ? string.Empty
                : $"<{string.Join(", ", current.TypeParameters.Select(static p => EscapeIdentifier(p.Name)))}>";

            declarations.Add($"partial {kind} {EscapeIdentifier(current.Name)}{typeParameters}");
        }

        declarations.Reverse();
        return new([.. declarations]);
    }

    /// <summary>
    /// A unique file name: the namespace, the containing type names (with their arity when generic),
    /// and <paramref name="memberName"/>, for example <c>App.Outer.Feature_1.Register.g.cs</c>.
    /// </summary>
    public static string GetHintName(INamedTypeSymbol type, string memberName)
    {
        var names = new List<string> { memberName };
        for (var current = type; current is not null; current = current.ContainingType)
        {
            names.Add(current.Arity == 0 ? current.Name : $"{current.Name}_{current.Arity}");
        }

        var ns = GetNamespace(type);
        if (ns.Length > 0) names.Add(ns);

        names.Reverse();
        return string.Join(".", names) + ".g.cs";
    }

    public static string GetNamespace(INamedTypeSymbol type) =>
        type.ContainingNamespace.IsGlobalNamespace ? string.Empty : type.ContainingNamespace.ToDisplayString();

    public static string EscapeIdentifier(string name) =>
        SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;
}
