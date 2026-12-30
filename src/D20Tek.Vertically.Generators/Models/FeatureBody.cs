namespace D20Tek.Vertically.Generators.Models;

/// <summary>A partial feature with no <c>Register</c> method, which the generator writes.</summary>
/// <param name="HintName">The unique generated file name.</param>
/// <param name="Namespace">The containing namespace, or an empty string for the global namespace.</param>
/// <param name="Declarations">The partial declarations of the containing types and the feature, outermost first.</param>
/// <param name="Members">The nested handlers and validators to register, sorted by type name.</param>
internal sealed record FeatureBody(
    string HintName,
    string Namespace,
    EquatableArray<string> Declarations,
    EquatableArray<SliceType> Members);
