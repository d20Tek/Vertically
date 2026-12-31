using D20Tek.Vertically.Generators.Discovery;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace D20Tek.Vertically.Generators.Analysis;

/// <summary>
/// VERT005 for hand-written <c>Register</c> methods: a nested handler or validator that no
/// registration call in the method names as a type argument. A hand-written <c>Register</c> doesn't
/// opt the project in, so its diagnostics go to the <c>report</c> callback, which holds them until the
/// project's signals are known.
/// </summary>
internal static class HandWrittenRegisterAnalysis
{
    public static void Analyze(OperationBlockAnalysisContext context, Action<Diagnostic> report)
    {
        if (context.OwningSymbol is not IMethodSymbol method || !IsFeatureRegister(method)) return;

        var registered = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
        foreach (var operation in context.OperationBlocks.SelectMany(static block => block.DescendantsAndSelf()))
        {
            if (operation is IInvocationOperation invocation)
            {
                foreach (var typeArgument in invocation.TargetMethod.TypeArguments)
                {
                    registered.Add(typeArgument.OriginalDefinition);
                }
            }

            // The builder is handed to code outside Vertically, which may register anything, so stay
            // quiet. An __arglist argument has no parameter, so it counts as outside.
            if (operation is IArgumentOperation argument &&
                argument.Parameter?.ContainingAssembly.Name != "D20Tek.Vertically" &&
                IsBuilder(argument.Value.Type))
            {
                return;
            }
        }

        var feature = method.ContainingType;
        foreach (var slice in FeatureBodyDiscovery.GetNestedSlices(feature, context.Compilation, context.CancellationToken))
        {
            if (!registered.Contains(slice.Type))
            {
                report(Diagnostic.Create(
                    Descriptors.NeverRegistered, slice.Type.Locations[0], slice.Type.Name, feature.Name, "its Register method never registers it"));
            }
        }
    }

    // The method implements IFeature.Register for a feature Vertically can run. Generated Register
    // methods never get here, because the analyzer skips generated code.
    private static bool IsFeatureRegister(IMethodSymbol method)
    {
        var feature = method.ContainingType;
        if (!VerticallySymbols.IsInstantiableClass(feature) || VerticallySymbols.IsExcluded(feature)) return false;

        var featureInterface = feature.AllInterfaces.FirstOrDefault(static i => VerticallySymbols.IsCoreType(i, "IFeature"));
        return featureInterface is not null &&
            SymbolEqualityComparer.Default.Equals(
                feature.FindImplementationForInterfaceMember(featureInterface.GetMembers("Register")[0]),
                method);
    }

    private static bool IsBuilder(ITypeSymbol? type) =>
        VerticallySymbols.IsRegistrationType(type, "IVerticallyBuilder") ||
        VerticallySymbols.IsRegistrationType(type, "IHandlerRegistrationBuilder");
}
