namespace D20Tek.Vertically.Generators.Models;

/// <summary>A user-declared <c>[RegisterBehavior]</c> partial method the generator implements.</summary>
/// <param name="HintName">The unique generated file name.</param>
/// <param name="Namespace">The containing namespace, or an empty string for the global namespace.</param>
/// <param name="ContainingTypes">The partial declarations of the containing types, outermost first.</param>
/// <param name="Signature">The method signature to emit, without attributes.</param>
/// <param name="ParameterName">The escaped builder parameter name.</param>
/// <param name="LambdaParameterName">A callback parameter name that doesn't clash with the builder parameter.</param>
/// <param name="BehaviorType">The open generic behavior as written in <c>typeof</c>, for example <c>global::App.Retry&lt;,&gt;</c>.</param>
/// <param name="Entries">One entry per request and result pair: closed forms first, then skips, each sorted.</param>
internal sealed record BehaviorMethod(
    string HintName,
    string Namespace,
    EquatableArray<string> ContainingTypes,
    string Signature,
    string ParameterName,
    string LambdaParameterName,
    string BehaviorType,
    EquatableArray<BehaviorMapEntry> Entries);

/// <summary>How the behavior applies to the handlers of one request and result.</summary>
/// <param name="RequestType">The <c>global::</c> qualified request type.</param>
/// <param name="ResultType">The <c>global::</c> qualified result type.</param>
/// <param name="ClosedBehaviorType">
/// The behavior closed over the pair, or <see langword="null"/> when its constraints exclude the pair.
/// </param>
internal sealed record BehaviorMapEntry(string RequestType, string ResultType, string? ClosedBehaviorType);
