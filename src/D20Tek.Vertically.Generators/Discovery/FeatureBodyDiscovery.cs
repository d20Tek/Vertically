using D20Tek.Vertically.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace D20Tek.Vertically.Generators.Discovery;

/// <summary>
/// Finds partial features that need a generated <c>Register</c> method and the nested handlers and
/// validators it registers (design section 3.3).
/// </summary>
internal static class FeatureBodyDiscovery
{
    private static readonly string[] FeatureName = ["IFeature"];

    /// <summary>Cheap syntax check: a partial class or record class whose own base list spells <c>IFeature</c>.</summary>
    public static bool IsCandidate(SyntaxNode node) =>
        SliceTypeDiscovery.IsClassDeclaration(node, out var bases) &&
        ((TypeDeclarationSyntax)node).Modifiers.Any(SyntaxKind.PartialKeyword) &&
        SliceTypeDiscovery.NamesAny(bases, FeatureName);

    /// <summary>
    /// Describes the feature, or returns <see langword="null"/> when it already has a <c>Register</c>
    /// method, its <c>IFeature</c> is not Vertically's, another of its declarations names
    /// <c>IFeature</c> first, or a containing type is not partial.
    /// </summary>
    public static FeatureBody? Describe(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        var feature = (INamedTypeSymbol)context.SemanticModel.GetDeclaredSymbol(context.Node, cancellationToken)!;
        var featureInterface = feature.Interfaces.FirstOrDefault(static i => VerticallySymbols.IsCoreType(i, "IFeature"));
        if (featureInterface is null ||
            !IsFirstFeatureDeclaration(feature, context.Node, cancellationToken) ||
            feature.FindImplementationForInterfaceMember(featureInterface.GetMembers("Register")[0]) is not null ||
            !TypeDeclarations.AreAllPartial(feature, cancellationToken))
        {
            return null;
        }

        var scope = new MemberScope(feature, context.SemanticModel.Compilation, VerticallySymbols.IsInObsoleteContext(feature));
        var members = new List<SliceType>();
        CollectMembers(feature, scope, members, cancellationToken);

        return new FeatureBody(
            TypeDeclarations.GetHintName(feature, "Register"),
            TypeDeclarations.GetNamespace(feature),
            TypeDeclarations.GetDeclarations(feature),
            new([.. members.OrderBy(static m => m.TypeName, StringComparer.Ordinal)]));
    }

    // Only one declaration of a partial feature may emit Register, so pick the first that names IFeature.
    private static bool IsFirstFeatureDeclaration(INamedTypeSymbol feature, SyntaxNode node, CancellationToken cancellationToken) =>
        feature.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(cancellationToken))
            .First(static declaration =>
                SliceTypeDiscovery.IsClassDeclaration(declaration, out var bases) &&
                SliceTypeDiscovery.NamesAny(bases, FeatureName)) == node;

    // Walks nested types at any depth. A nested concrete feature registers its own types, a generic
    // nested type can't be named without its type arguments, and an excluded type is skipped with
    // everything inside it.
    private static void CollectMembers(INamedTypeSymbol container, MemberScope scope, List<SliceType> members, CancellationToken cancellationToken)
    {
        foreach (var nested in container.GetTypeMembers())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (nested.TypeParameters.Length > 0 || VerticallySymbols.HasExcludeAttribute(nested)) continue;
            if (VerticallySymbols.IsInstantiableClass(nested) && VerticallySymbols.IsFeature(nested)) continue;

            if (DescribeMember(nested, scope) is { } member) members.Add(member);
            CollectMembers(nested, scope, members, cancellationToken);
        }
    }

    private static SliceType? DescribeMember(INamedTypeSymbol type, MemberScope scope)
    {
        if (!VerticallySymbols.IsInstantiableClass(type)) return null;

        var isValidator = VerticallySymbols.IsValidator(type);
        var handlers = SliceTypeDiscovery.GetHandlerInterfaces(type);
        if (!isValidator && handlers.Count == 0) return null;

        if (!scope.CanReference(type) || handlers.Any(h => !h.TypeArguments.All(scope.CanReference))) return null;

        return new SliceType(
            type.ToDisplayString(VerticallySymbols.TypeNameFormat),
            TypeDeclarations.GetNamespace(type),
            IsFeature: false,
            isValidator,
            IsOwnedByFeature: true,
            SliceTypeDiscovery.DescribeContracts(handlers));
    }

    /// <summary>
    /// What code inside the feature can reference without errors or warnings. Private nested types
    /// are fine there; file-local types are not, because the generated file is a different file.
    /// Inside an obsolete feature, obsolete types don't warn.
    /// </summary>
    private sealed class MemberScope(INamedTypeSymbol feature, Compilation compilation, bool isObsoleteContext)
    {
        // Besides named types and arrays, only the feature's own type parameters reach here.
        public bool CanReference(ITypeSymbol type) => type switch
        {
            IArrayTypeSymbol array => CanReference(array.ElementType),
            INamedTypeSymbol named => CanReference(named),
            _ => true,
        };

        private bool CanReference(INamedTypeSymbol type)
        {
            if (type.TypeKind == TypeKind.Error || !compilation.IsSymbolAccessibleWithin(type.OriginalDefinition, feature))
            {
                return false;
            }

            for (var current = type; current is not null; current = current.ContainingType)
            {
                if (current.IsFileLocal || (!isObsoleteContext && VerticallySymbols.IsObsolete(current))) return false;
                if (!current.TypeArguments.All(CanReference)) return false;
            }

            return true;
        }
    }
}
