using D20Tek.Vertically.Generators.Discovery;
using D20Tek.Vertically.Generators.Emit;
using D20Tek.Vertically.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace D20Tek.Vertically.Generators;

/// <summary>
/// Implements <c>[RegisterSlices]</c> partial methods with typed, reflection-free calls that
/// register the project's features, handlers, and validators, writes the <c>Register</c>
/// method of partial features that don't declare one, and implements <c>[RegisterBehavior]</c>
/// methods with a map of the behavior closed over each request. Each output exists only for its own
/// opt-in signal (one of those methods, or a partial feature), so a project with none gets nothing,
/// and the slice types are never described unless a <c>[RegisterSlices]</c> method asks for them.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class VerticallyGenerator : IIncrementalGenerator
{
    /// <summary>Tracking names for the pipeline steps, used by the caching tests.</summary>
    internal static class TrackingNames
    {
        public const string SliceTypes = nameof(SliceTypes);
        public const string AllSliceTypes = nameof(AllSliceTypes);
        public const string SlicesMethods = nameof(SlicesMethods);
        public const string FeatureBodies = nameof(FeatureBodies);
        public const string BehaviorMethods = nameof(BehaviorMethods);
    }

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var sliceTypes = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => SliceTypeDiscovery.IsCandidate(node),
                static (syntaxContext, cancellationToken) => SliceTypeDiscovery.Describe(syntaxContext, cancellationToken))
            .Where(static type => type is not null)
            .Select(static (type, _) => type!)
            .WithTrackingName(TrackingNames.SliceTypes);

        // A partial class yields one candidate per declaration with a base list, so remove repeats.
        var allSliceTypes = sliceTypes
            .Collect()
            .Select(static (types, _) => new EquatableArray<SliceType>(
                [.. types.Distinct().OrderBy(static t => t.TypeName, StringComparer.Ordinal)]))
            .WithTrackingName(TrackingNames.AllSliceTypes);

        var slicesMethods = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                VerticallySymbols.RegisterSlicesAttribute,
                static (node, _) => node is MethodDeclarationSyntax,
                static (attributeContext, cancellationToken) => SlicesMethodDiscovery.Describe(attributeContext, cancellationToken))
            .Where(static method => method is not null)
            .Select(static (method, _) => method!)
            .WithTrackingName(TrackingNames.SlicesMethods);

        context.RegisterSourceOutput(
            slicesMethods.Combine(allSliceTypes),
            static (productionContext, input) =>
                productionContext.AddSource(input.Left.HintName, SlicesMethodEmitter.Emit(input.Left, input.Right)));

        var featureBodies = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => FeatureBodyDiscovery.IsCandidate(node),
                static (syntaxContext, cancellationToken) => FeatureBodyDiscovery.Describe(syntaxContext, cancellationToken))
            .Where(static body => body is not null)
            .Select(static (body, _) => body!)
            .WithTrackingName(TrackingNames.FeatureBodies);

        context.RegisterSourceOutput(
            featureBodies,
            static (productionContext, body) => productionContext.AddSource(body.HintName, FeatureBodyEmitter.Emit(body)));

        // Closing a behavior needs every handler symbol, so this step reruns on each compilation. It
        // only exists when a [RegisterBehavior] method does, and its model is equatable, so the
        // output is still cached.
        var behaviorMethods = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                VerticallySymbols.RegisterBehaviorAttribute,
                static (node, _) => node is MethodDeclarationSyntax,
                static (attributeContext, _) => attributeContext)
            .Combine(context.CompilationProvider)
            .Select(static (input, cancellationToken) => BehaviorMethodDiscovery.Describe(input.Left, input.Right, cancellationToken))
            .Where(static method => method is not null)
            .Select(static (method, _) => method!)
            .WithTrackingName(TrackingNames.BehaviorMethods);

        context.RegisterSourceOutput(
            behaviorMethods,
            static (productionContext, method) => productionContext.AddSource(method.HintName, BehaviorMethodEmitter.Emit(method)));
    }
}
