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

    /// <summary>Whether a type gets a generated <c>Register</c> method.</summary>
    public enum RegisterStatus
    {
        /// <summary>Not a partial feature without its own <c>Register</c>.</summary>
        NotGenerated,

        /// <summary>The generator writes <c>Register</c>.</summary>
        Generated,

        /// <summary>It would be generated, but a containing type isn't partial (VERT012).</summary>
        ContainerNotPartial,
    }

    /// <summary>Cheap syntax check: a partial class or record class whose own base list spells <c>IFeature</c>.</summary>
    public static bool IsCandidate(SyntaxNode node) =>
        SliceTypeDiscovery.IsClassDeclaration(node, out var bases) &&
        ((TypeDeclarationSyntax)node).Modifiers.Any(SyntaxKind.PartialKeyword) &&
        SliceTypeDiscovery.NamesAny(bases, FeatureName);

    /// <summary>
    /// Describes the feature, or returns <see langword="null"/> when <see cref="GetRegisterStatus"/>
    /// says not to generate, or another of its declarations names <c>IFeature</c> first.
    /// </summary>
    public static FeatureBody? Describe(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        var feature = (INamedTypeSymbol)context.SemanticModel.GetDeclaredSymbol(context.Node, cancellationToken)!;
        if (GetRegisterStatus(feature, cancellationToken) != RegisterStatus.Generated ||
            !IsFirstFeatureDeclaration(feature, context.Node, cancellationToken))
        {
            return null;
        }

        var members = GetNestedSlices(feature, context.SemanticModel.Compilation, cancellationToken)
            .Where(static slice => slice.Problem == ReferenceProblem.None)
            .Select(static slice => new SliceType(
                slice.Type.ToDisplayString(VerticallySymbols.TypeNameFormat),
                TypeDeclarations.GetNamespace(slice.Type),
                IsFeature: false,
                slice.IsValidator,
                IsOwnedByFeature: true,
                SliceTypeDiscovery.DescribeContracts(slice.Handlers)))
            .OrderBy(static m => m.TypeName, StringComparer.Ordinal);

        return new FeatureBody(
            TypeDeclarations.GetHintName(feature, "Register"),
            TypeDeclarations.GetNamespace(feature),
            TypeDeclarations.GetDeclarations(feature),
            new([.. members]));
    }

    /// <summary>
    /// <c>Register</c> is generated when a partial declaration of the type names Vertically's
    /// <c>IFeature</c> and the type has no <c>Register</c> other than one this generator wrote.
    /// </summary>
    public static RegisterStatus GetRegisterStatus(INamedTypeSymbol type, CancellationToken cancellationToken)
    {
        var featureInterface = type.Interfaces.FirstOrDefault(static i => VerticallySymbols.IsCoreType(i, "IFeature"));
        if (featureInterface is null ||
            !type.DeclaringSyntaxReferences.Any(reference => IsCandidate(reference.GetSyntax(cancellationToken))))
        {
            return RegisterStatus.NotGenerated;
        }

        if (type.FindImplementationForInterfaceMember(featureInterface.GetMembers("Register")[0]) is IMethodSymbol register &&
            !VerticallySymbols.IsGeneratedByVertically(register))
        {
            return RegisterStatus.NotGenerated;
        }

        return TypeDeclarations.FindNonPartial(type, cancellationToken) is null
            ? RegisterStatus.Generated
            : RegisterStatus.ContainerNotPartial;
    }

    /// <summary>
    /// The concrete handlers and validators nested in the feature at any depth, and what keeps code
    /// inside the feature from naming each one. Descent stops at nested concrete features, which
    /// register their own types, at generic nested types, which can't be named without type
    /// arguments, and at excluded types.
    /// </summary>
    public static List<NestedSlice> GetNestedSlices(INamedTypeSymbol feature, Compilation compilation, CancellationToken cancellationToken)
    {
        var scope = new MemberScope(feature, compilation, VerticallySymbols.IsInObsoleteContext(feature));
        var slices = new List<NestedSlice>();
        CollectMembers(feature, scope, slices, cancellationToken);
        return slices;
    }

    // Only one declaration of a partial feature may emit Register, so pick the first that names IFeature.
    private static bool IsFirstFeatureDeclaration(INamedTypeSymbol feature, SyntaxNode node, CancellationToken cancellationToken) =>
        feature.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(cancellationToken))
            .First(static declaration =>
                SliceTypeDiscovery.IsClassDeclaration(declaration, out var bases) &&
                SliceTypeDiscovery.NamesAny(bases, FeatureName)) == node;

    private static void CollectMembers(INamedTypeSymbol container, MemberScope scope, List<NestedSlice> slices, CancellationToken cancellationToken)
    {
        foreach (var nested in container.GetTypeMembers())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (nested.TypeParameters.Length > 0 || VerticallySymbols.HasExcludeAttribute(nested)) continue;
            if (VerticallySymbols.IsInstantiableClass(nested) && VerticallySymbols.IsFeature(nested)) continue;

            if (DescribeMember(nested, scope) is { } slice) slices.Add(slice);
            CollectMembers(nested, scope, slices, cancellationToken);
        }
    }

    private static NestedSlice? DescribeMember(INamedTypeSymbol type, MemberScope scope)
    {
        if (!VerticallySymbols.IsInstantiableClass(type)) return null;

        var isValidator = VerticallySymbols.IsValidator(type);
        var handlers = SliceTypeDiscovery.GetHandlerInterfaces(type);
        if (!isValidator && handlers.Count == 0) return null;

        var problem = handlers
            .SelectMany(static h => h.TypeArguments)
            .Aggregate(scope.GetProblem(type), (worst, argument) => VerticallySymbols.Worst(worst, scope.GetProblem(argument)));
        return new NestedSlice(type, isValidator, handlers, problem);
    }

    /// <summary>A handler or validator nested in a feature.</summary>
    /// <param name="Type">The nested type.</param>
    /// <param name="IsValidator">It implements a validator interface.</param>
    /// <param name="Handlers">Its closed handler interfaces.</param>
    /// <param name="Problem">What keeps code inside the feature from naming it or its contracts.</param>
    public sealed record NestedSlice(INamedTypeSymbol Type, bool IsValidator, List<INamedTypeSymbol> Handlers, ReferenceProblem Problem);

    /// <summary>
    /// What code inside the feature can reference without errors or warnings. Private nested types
    /// are fine there; file-local types are not, because the generated file is a different file.
    /// Inside an obsolete feature, obsolete types don't warn.
    /// </summary>
    private sealed class MemberScope(INamedTypeSymbol feature, Compilation compilation, bool isObsoleteContext)
    {
        // Besides named types and arrays, only the feature's own type parameters reach here.
        public ReferenceProblem GetProblem(ITypeSymbol type) => type switch
        {
            IArrayTypeSymbol array => GetProblem(array.ElementType),
            INamedTypeSymbol named => GetProblem(named),
            _ => ReferenceProblem.None,
        };

        private ReferenceProblem GetProblem(INamedTypeSymbol type)
        {
            if (type.TypeKind == TypeKind.Error) return ReferenceProblem.Unnameable;

            var problem = compilation.IsSymbolAccessibleWithin(type.OriginalDefinition, feature)
                ? ReferenceProblem.None
                : ReferenceProblem.Inaccessible;
            for (var current = type; current is not null; current = current.ContainingType)
            {
                if (current.IsFileLocal) problem = VerticallySymbols.Worst(problem, ReferenceProblem.Inaccessible);
                if (!isObsoleteContext && VerticallySymbols.IsObsolete(current))
                {
                    problem = VerticallySymbols.Worst(problem, ReferenceProblem.Obsolete);
                }

                foreach (var argument in current.TypeArguments)
                {
                    problem = VerticallySymbols.Worst(problem, GetProblem(argument));
                }
            }

            return problem;
        }
    }
}
