using D20Tek.Vertically.Generators.Discovery;
using D20Tek.Vertically.Generators.Emit;
using D20Tek.Vertically.Generators.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace D20Tek.Vertically.Generators;

/// <summary>
/// Implements <c>[RegisterSlices]</c> partial methods with typed, reflection-free calls that
/// register the project's features, handlers, and validators.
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
    }
}
