using Microsoft.CodeAnalysis;

namespace D20Tek.Vertically.Generators.Discovery;

/// <summary>
/// Symbol checks shared by discovery. They mirror the rules assembly scanning applies in
/// <c>HandlerTypeInspector</c>, so the generator and the scan register the same types.
/// </summary>
internal static class VerticallySymbols
{
    public const string RegisterSlicesAttribute = "D20Tek.Vertically.RegisterSlicesAttribute";

    /// <summary>The simple names a class must spell in its own base list to be considered.</summary>
    public static readonly string[] ContractNames =
        ["IFeature", "ICommandHandler", "IQueryHandler", "IValidator", "IAsyncValidator"];

    public static readonly SymbolDisplayFormat TypeNameFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public static bool IsCoreType(ITypeSymbol? type, string metadataName) =>
        IsInNamespace(type, metadataName, "D20Tek", "Vertically");

    public static bool IsRegistrationType(ITypeSymbol? type, string metadataName) =>
        IsInNamespace(type, metadataName, "D20Tek", "Vertically", "Registration");

    public static bool IsFeature(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(static i => IsCoreType(i, "IFeature"));

    public static bool IsValidator(INamedTypeSymbol type) =>
        type.AllInterfaces.Any(static i => IsCoreType(i, "IValidator`1") || IsCoreType(i, "IAsyncValidator`1"));

    /// <summary>A non-abstract, non-static class with no type parameters on it or any containing type.</summary>
    public static bool IsConcreteClass(INamedTypeSymbol type) =>
        IsInstantiableClass(type) && !TypeDeclarations.IsInGenericContext(type);

    /// <summary>A non-abstract, non-static class. Its containing types may be generic.</summary>
    public static bool IsInstantiableClass(INamedTypeSymbol type) =>
        type is { TypeKind: TypeKind.Class, IsAbstract: false, IsStatic: false };

    /// <summary>The type, or a type that contains it, is marked <c>[ExcludeFromRegistration]</c>.</summary>
    public static bool IsExcluded(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (HasExcludeAttribute(current)) return true;
        }

        return false;
    }

    /// <summary>The type itself is marked <c>[ExcludeFromRegistration]</c>.</summary>
    public static bool HasExcludeAttribute(INamedTypeSymbol type) =>
        type.GetAttributes().Any(static a => IsCoreType(a.AttributeClass, "ExcludeFromRegistrationAttribute"));

    /// <summary>The type, or a type that contains it, is marked <see cref="ObsoleteAttribute"/>.</summary>
    public static bool IsInObsoleteContext(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (IsObsolete(current)) return true;
        }

        return false;
    }

    /// <summary>The type itself is marked <see cref="ObsoleteAttribute"/>.</summary>
    public static bool IsObsolete(INamedTypeSymbol type) =>
        type.GetAttributes().Any(static a => IsInNamespace(a.AttributeClass, "ObsoleteAttribute", "System"));

    /// <summary>
    /// The type can be referenced from generated code in another class of the same assembly without
    /// errors or warnings: it and every containing type and type argument are public or internal,
    /// and none is file-local or <see cref="ObsoleteAttribute"/>, which would raise CS0612, CS0618,
    /// or CS0619 inside the generated file.
    /// Type parameters can't be named outside their declaration, and a class can't implement an
    /// interface over <c>dynamic</c> or a pointer, so every other kind of type is rejected.
    /// </summary>
    public static bool IsReferenceable(ITypeSymbol type) => type switch
    {
        IArrayTypeSymbol array => IsReferenceable(array.ElementType),
        INamedTypeSymbol named => IsReferenceable(named),
        _ => false,
    };

    private static bool IsReferenceable(INamedTypeSymbol type)
    {
        if (type.TypeKind == TypeKind.Error) return false;

        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.IsFileLocal ||
                current.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal) ||
                IsObsolete(current))
            {
                return false;
            }

            if (!current.TypeArguments.All(IsReferenceable)) return false;
        }

        return true;
    }

    private static bool IsInNamespace(ITypeSymbol? type, string metadataName, params string[] namespaceParts)
    {
        if (type?.OriginalDefinition is not INamedTypeSymbol definition || definition.MetadataName != metadataName)
        {
            return false;
        }

        // The global namespace has an empty name, so a part never matches it and the walk
        // stops there before reaching its null container.
        var current = definition.ContainingNamespace;
        for (var i = namespaceParts.Length - 1; i >= 0; i--)
        {
            if (current.Name != namespaceParts[i]) return false;
            current = current.ContainingNamespace;
        }

        return current.IsGlobalNamespace;
    }
}
