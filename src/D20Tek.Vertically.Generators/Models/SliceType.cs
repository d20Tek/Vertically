namespace D20Tek.Vertically.Generators.Models;

/// <summary>Whether a handler contract is a command or a query handler.</summary>
internal enum HandlerKind
{
    Command,
    Query,
}

/// <summary>One closed handler interface a slice type implements, as emitted type names.</summary>
internal sealed record HandlerContract(HandlerKind Kind, string RequestType, string ResultType);

/// <summary>
/// A concrete type the generator can register: a feature, a handler, a validator, or a mix.
/// Holds names and flags only, never symbols, so the pipeline can cache it.
/// </summary>
/// <param name="TypeName">The <c>global::</c> qualified type name.</param>
/// <param name="Namespace">The containing namespace, or an empty string for the global namespace.</param>
/// <param name="IsFeature">The type implements <c>IFeature</c>.</param>
/// <param name="IsValidator">The type implements <c>IValidator&lt;T&gt;</c> or <c>IAsyncValidator&lt;T&gt;</c>.</param>
/// <param name="IsOwnedByFeature">The type is nested inside a feature, which registers it.</param>
/// <param name="Handlers">The handler contracts the type implements, sorted.</param>
internal sealed record SliceType(
    string TypeName,
    string Namespace,
    bool IsFeature,
    bool IsValidator,
    bool IsOwnedByFeature,
    EquatableArray<HandlerContract> Handlers);
