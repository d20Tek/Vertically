using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace D20Tek.Vertically.Generators.Analysis;

/// <summary>The diagnostics <see cref="SliceAnalyzer"/> reports (design section 8). IDs are permanent once released.</summary>
internal static class Descriptors
{
    private const string Category = "Vertically";

    public static readonly DiagnosticDescriptor DuplicateHandler = new(
        "VERT001",
        "Request has more than one handler",
        "'{0}' is implemented by both '{1}' and '{2}', so registration fails at startup; remove one or mark it [ExcludeFromRegistration]",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor TooPrivate = new(
        "VERT002",
        "Slice type is too private for generated registration",
        "Generated code can't reference '{0}' because it, or a type its contract names, is private or file-local; make them internal or public, or mark '{0}' [ExcludeFromRegistration]",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor InheritedContract = new(
        "VERT003",
        "Slice contract is only inherited",
        "'{0}' only inherits '{1}', so [RegisterSlices] doesn't find it; name the interface in its own base list",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor NoFeatureConstructor = new(
        "VERT004",
        "Feature has no public parameterless constructor",
        "Feature '{0}' needs a public parameterless constructor, because Vertically creates it to call Register",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor NeverRegistered = new(
        "VERT005",
        "Nested handler or validator is never registered",
        "'{0}' is nested in feature '{1}', but {2}",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor NoHandler = new(
        "VERT006",
        "Request has no handler",
        "'{0}' has no handler in this project",
        Category,
        DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor WrongShape = new(
        "VERT007",
        "Registration method has the wrong shape",
        "{0} method '{1}' can't be generated: {2}",
        Category,
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NothingToRegister = new(
        "VERT008",
        "Generated Register has nothing to register",
        "Feature '{0}' has no nested handlers or validators, so its generated Register does nothing",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor NamespaceMatchesNothing = new(
        "VERT009",
        "Namespace filter matches nothing",
        "[RegisterSlices] method '{0}' is limited to namespace '{1}', which has no features, handlers, or validators it can register",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor ReflectionRegistration = new(
        "VERT010",
        "Reflection-based registration has a generated alternative",
        "{0} uses reflection; a {1} method does the same with generated code that is trim- and AOT-safe",
        Category,
        DiagnosticSeverity.Info,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor ObsoleteSlice = new(
        "VERT011",
        "Obsolete slice type is not registered",
        "'{0}', or a type its contract names, is obsolete, so generated registration leaves it out; register it by hand or mark it [ExcludeFromRegistration]",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    public static readonly DiagnosticDescriptor ContainerNotPartial = new(
        "VERT012",
        "Feature's containing type is not partial",
        "Register can't be generated for feature '{0}' because its containing type '{1}' is not partial",
        Category,
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static ImmutableArray<DiagnosticDescriptor> All { get; } =
    [
        DuplicateHandler,
        TooPrivate,
        InheritedContract,
        NoFeatureConstructor,
        NeverRegistered,
        NoHandler,
        WrongShape,
        NothingToRegister,
        NamespaceMatchesNothing,
        ReflectionRegistration,
        ObsoleteSlice,
        ContainerNotPartial,
    ];
}
