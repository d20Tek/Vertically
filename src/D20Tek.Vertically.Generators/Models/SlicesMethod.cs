namespace D20Tek.Vertically.Generators.Models;

/// <summary>A user-declared <c>[RegisterSlices]</c> partial method the generator implements.</summary>
/// <param name="HintName">The unique generated file name.</param>
/// <param name="Namespace">The containing namespace, or an empty string for the global namespace.</param>
/// <param name="ContainingTypes">The partial declarations of the containing types, outermost first.</param>
/// <param name="Signature">The method signature to emit, without attributes.</param>
/// <param name="ParameterName">The escaped builder parameter name.</param>
/// <param name="LambdaParameterName">A callback parameter name that doesn't clash with the builder parameter.</param>
/// <param name="NamespaceFilter">The namespace the method is limited to, or <see langword="null"/> for every slice.</param>
internal sealed record SlicesMethod(
    string HintName,
    string Namespace,
    EquatableArray<string> ContainingTypes,
    string Signature,
    string ParameterName,
    string LambdaParameterName,
    string? NamespaceFilter);
