using System.Collections.Immutable;
using D20Tek.Vertically.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace D20Tek.Vertically.Generators.Discovery;

/// <summary>
/// Turns <c>[RegisterBehavior]</c> method declarations into <see cref="BehaviorMethod"/> models, closing
/// the behavior over every handler contract in the project at build time (design section 7).
/// </summary>
internal static class BehaviorMethodDiscovery
{
    private const string BuilderName = "IBehaviorRegistrationBuilder";

    /// <summary>
    /// Describes a <c>[RegisterBehavior]</c> method, or returns <see langword="null"/> when its shape or
    /// behavior type is wrong. A wrong shape produces no implementation, and VERT007 says why.
    /// </summary>
    public static BehaviorMethod? Describe(
        GeneratorAttributeSyntaxContext context,
        Compilation compilation,
        CancellationToken cancellationToken)
    {
        // The pipeline's predicate only lets method declarations through.
        var method = (IMethodSymbol)context.TargetSymbol;
        var behaviorType = GetBehaviorType(context.Attributes[0]);
        if (GetShapeProblem(method, behaviorType, cancellationToken) is not null) return null;

        var unbound = (INamedTypeSymbol)behaviorType!;
        var (signature, parameterName) = RegistrationMethodShape.GetSignature(method, (MethodDeclarationSyntax)context.TargetNode);
        return new BehaviorMethod(
            TypeDeclarations.GetHintName(method.ContainingType, method.Name),
            TypeDeclarations.GetNamespace(method.ContainingType),
            TypeDeclarations.GetDeclarations(method.ContainingType),
            signature,
            parameterName,
            RegistrationMethodShape.GetLambdaParameterName(method, "map"),
            unbound.ToDisplayString(VerticallySymbols.TypeNameFormat),
            GetMapEntries(unbound.OriginalDefinition, compilation, cancellationToken));
    }

    /// <summary>The type passed to the attribute, or <see langword="null"/> when it is missing.</summary>
    public static ITypeSymbol? GetBehaviorType(AttributeData attribute) =>
        attribute.ConstructorArguments.FirstOrDefault().Value as ITypeSymbol;

    /// <summary>Why the generator can't implement the method, or <see langword="null"/> when it can.</summary>
    public static string? GetShapeProblem(IMethodSymbol method, ITypeSymbol? behaviorType, CancellationToken cancellationToken) =>
        RegistrationMethodShape.GetProblem(method, BuilderName, cancellationToken) ?? GetBehaviorTypeProblem(behaviorType);

    /// <summary>
    /// Why the type can't be closed per request, or <see langword="null"/> when it can: it must be a
    /// non-abstract open generic class with two type parameters and no generic container, implementing
    /// <c>IPipelineBehavior&lt;TRequest, TResult&gt;</c> with them in that order, as <c>Add(Type)</c> assumes.
    /// </summary>
    public static string? GetBehaviorTypeProblem(ITypeSymbol? type)
    {
        if (type is not INamedTypeSymbol { IsUnboundGenericType: true } unbound)
        {
            return "its behavior type must be an open generic type, such as typeof(RetryBehavior<,>)";
        }

        var behavior = unbound.OriginalDefinition;
        var name = unbound.ToDisplayString();
        if (behavior.TypeKind != TypeKind.Class || behavior.IsAbstract)
        {
            return $"'{name}' must be a non-abstract class";
        }

        if (behavior.Arity != 2 || (behavior.ContainingType is { } container && TypeDeclarations.IsInGenericContext(container)))
        {
            return $"'{name}' must have two type parameters and no generic containing type";
        }

        return ImplementsOwnPipelineBehavior(behavior)
            ? null
            : $"'{name}' must implement IPipelineBehavior<TRequest, TResult> with its own two type parameters, in that order";
    }

    /// <summary>
    /// One entry per request and result pair that a handler in the project names. A pair generated code
    /// can't name is left out, and VERT002 or VERT011 reports its handler.
    /// </summary>
    public static EquatableArray<BehaviorMapEntry> GetMapEntries(
        INamedTypeSymbol behavior,
        Compilation compilation,
        CancellationToken cancellationToken)
    {
        var entries = new HashSet<BehaviorMapEntry>();
        foreach (var type in GetAllTypes(compilation.Assembly.GlobalNamespace))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!SliceTypeDiscovery.IsSliceType(type, out _, out _, out var handlers)) continue;

            foreach (var handler in handlers.Where(static h => SliceTypeDiscovery.GetContractProblem([h]) == ReferenceProblem.None))
            {
                var closed = Satisfies(compilation, behavior, handler.TypeArguments)
                    ? behavior.Construct(handler.TypeArguments, handler.TypeArgumentNullableAnnotations).ToDisplayString(VerticallySymbols.TypeNameFormat)
                    : null;
                entries.Add(new BehaviorMapEntry(
                    handler.TypeArguments[0].ToDisplayString(VerticallySymbols.TypeNameFormat),
                    handler.TypeArguments[1].ToDisplayString(VerticallySymbols.TypeNameFormat),
                    closed));
            }
        }

        return new([.. entries
            .OrderBy(static e => e.ClosedBehaviorType is null)
            .ThenBy(static e => e.RequestType, StringComparer.Ordinal)
            .ThenBy(static e => e.ResultType, StringComparer.Ordinal)]);
    }

    /// <summary>
    /// Whether the arguments satisfy the behavior's constraints. Roslyn has no public check, so this
    /// applies the C# rules for <c>class</c>, <c>struct</c>, <c>unmanaged</c>, <c>new()</c>, and each
    /// constraint type after substituting the arguments. Nullability is not checked; <c>notnull</c>
    /// and nullable annotations only produce warnings.
    /// </summary>
    public static bool Satisfies(Compilation compilation, INamedTypeSymbol behavior, ImmutableArray<ITypeSymbol> arguments)
    {
        for (var i = 0; i < arguments.Length; i++)
        {
            var parameter = behavior.TypeParameters[i];
            var argument = arguments[i];

            if (parameter.HasReferenceTypeConstraint && !argument.IsReferenceType) return false;
            if (parameter.HasValueTypeConstraint && !IsNonNullableValueType(argument)) return false;
            if (parameter.HasUnmanagedTypeConstraint && !argument.IsUnmanagedType) return false;
            if (parameter.HasConstructorConstraint && !HasParameterlessConstructor(argument)) return false;

            foreach (var constraint in parameter.ConstraintTypes)
            {
                var target = Substitute(compilation, constraint, arguments);
                if (!SatisfiesConstraintType(compilation, argument, target)) return false;
            }
        }

        return true;
    }

    private static bool ImplementsOwnPipelineBehavior(INamedTypeSymbol behavior) =>
        behavior.AllInterfaces.Any(i =>
            VerticallySymbols.IsPipelineBehavior(i) &&
            SymbolEqualityComparer.Default.Equals(i.TypeArguments[0], behavior.TypeParameters[0]) &&
            SymbolEqualityComparer.Default.Equals(i.TypeArguments[1], behavior.TypeParameters[1]));

    private static bool IsNonNullableValueType(ITypeSymbol type) =>
        type.IsValueType && type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T;

    private static bool HasParameterlessConstructor(ITypeSymbol type) =>
        type.IsValueType ||
        (type is INamedTypeSymbol { TypeKind: TypeKind.Class, IsAbstract: false } named &&
         SliceTypeDiscovery.HasPublicParameterlessConstructor(named));

    // An identity, implicit reference, or boxing conversion satisfies a constraint type (C# spec 8.4.5).
    private static bool SatisfiesConstraintType(Compilation compilation, ITypeSymbol argument, ITypeSymbol constraint)
    {
        var conversion = ((CSharpCompilation)compilation).ClassifyConversion(argument, constraint);
        return conversion.IsIdentity || (conversion.IsImplicit && (conversion.IsReference || conversion.IsBoxing));
    }

    // Replaces the behavior's type parameters in a constraint type with the arguments. The behavior has
    // no generic containing type, so every type parameter in its constraints is its own. Other kinds of
    // type, such as dynamic in code that doesn't compile, are left as they are.
    private static ITypeSymbol Substitute(
        Compilation compilation,
        ITypeSymbol type,
        ImmutableArray<ITypeSymbol> arguments) =>
        type switch
        {
            ITypeParameterSymbol parameter => arguments[parameter.Ordinal],
            IArrayTypeSymbol array =>
                compilation.CreateArrayTypeSymbol(Substitute(compilation, array.ElementType, arguments), array.Rank),
            INamedTypeSymbol named => SubstituteNamed(compilation, named, arguments),
            _ => type,
        };

    // Rebuilds the type from its containing type outward, so Outer<TRequest>.Inner is substituted too.
    private static INamedTypeSymbol SubstituteNamed(
        Compilation compilation,
        INamedTypeSymbol type,
        ImmutableArray<ITypeSymbol> arguments)
    {
        var definition = type.OriginalDefinition;
        if (type.ContainingType is { } container)
        {
            var substitutedContainer = SubstituteNamed(compilation, container, arguments);
            definition = substitutedContainer.GetTypeMembers(definition.Name, definition.Arity).First();
        }

        return definition.Arity == 0
            ? definition
            : definition.Construct([.. type.TypeArguments.Select(a => Substitute(compilation, a, arguments))]);
    }

    private static IEnumerable<INamedTypeSymbol> GetAllTypes(INamespaceSymbol root)
    {
        var pending = new Stack<INamespaceOrTypeSymbol>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            if (current is INamedTypeSymbol type) yield return type;

            foreach (var member in current.GetMembers().OfType<INamespaceOrTypeSymbol>())
            {
                pending.Push(member);
            }
        }
    }
}
