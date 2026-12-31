using System.Collections.Concurrent;
using D20Tek.Vertically.Generators.Discovery;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace D20Tek.Vertically.Generators.Analysis;

/// <summary>
/// What <see cref="SliceAnalyzer"/> learns about one compilation. Types and methods are inspected as
/// they are analyzed; checks that need the whole project run at compilation end.
/// </summary>
internal sealed class ProjectSlices
{
    private readonly ConcurrentBag<SlicesMethodScope> _methods = [];
    private readonly ConcurrentBag<INamedTypeSymbol> _sliceTypes = [];
    private readonly ConcurrentBag<INamedTypeSymbol> _requests = [];
    private readonly ConcurrentBag<Diagnostic> _obsoleteNestedSlices = [];
    private readonly ConcurrentDictionary<ISymbol, byte> _handledRequests = new(SymbolEqualityComparer.Default);

    /// <summary>Reports per-type problems and remembers what the compilation-end checks need.</summary>
    public void AnalyzeType(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.TypeKind is TypeKind.Class or TypeKind.Struct && !type.IsAbstract && VerticallySymbols.IsRequest(type))
        {
            _requests.Add(type);
        }

        foreach (var handler in SliceTypeDiscovery.GetHandlerInterfaces(type))
        {
            _handledRequests.TryAdd(handler.TypeArguments[0].OriginalDefinition, 0);
        }

        if (SliceTypeDiscovery.IsSliceType(type, out var isFeature, out _, out _))
        {
            _sliceTypes.Add(type);
            if (isFeature && !SliceTypeDiscovery.HasPublicParameterlessConstructor(type))
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.NoFeatureConstructor, type.Locations[0], type.Name));
            }
        }

        AnalyzeGeneratedRegister(context, type);
        foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
        {
            AnalyzeSlicesMethod(context, method);
        }
    }

    /// <summary>Runs the checks that need every type in the project.</summary>
    public void Report(CompilationAnalysisContext context)
    {
        ReportDuplicateHandlers(context);
        ReportUnhandledRequests(context);
        foreach (var diagnostic in _obsoleteNestedSlices)
        {
            context.ReportDiagnostic(diagnostic);
        }

        // VERT002, 003, 009 and 011 only matter to types a [RegisterSlices] method would register.
        if (_methods.IsEmpty) return;

        ReportUndiscoverableSlices(context);
        ReportUnmatchedNamespaces(context);
    }

    // Partial features get a generated Register; report what it leaves out (VERT005, 008, 011, 012).
    private void AnalyzeGeneratedRegister(SymbolAnalysisContext context, INamedTypeSymbol type)
    {
        switch (FeatureBodyDiscovery.GetRegisterStatus(type, context.CancellationToken))
        {
            case FeatureBodyDiscovery.RegisterStatus.ContainerNotPartial:
                var container = TypeDeclarations.FindNonPartial(type, context.CancellationToken)!;
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.ContainerNotPartial, type.Locations[0], type.Name, container.Name));
                return;

            case FeatureBodyDiscovery.RegisterStatus.Generated:
                var slices = FeatureBodyDiscovery.GetNestedSlices(type, context.Compilation, context.CancellationToken);
                if (slices.Count == 0)
                {
                    context.ReportDiagnostic(Diagnostic.Create(Descriptors.NothingToRegister, type.Locations[0], type.Name));
                }

                foreach (var slice in slices)
                {
                    if (slice.Problem == ReferenceProblem.Inaccessible)
                    {
                        context.ReportDiagnostic(Diagnostic.Create(
                            Descriptors.NeverRegistered, slice.Type.Locations[0], slice.Type.Name, type.Name, "the generated Register can't access it"));
                    }
                    else if (slice.Problem == ReferenceProblem.Obsolete)
                    {
                        _obsoleteNestedSlices.Add(Diagnostic.Create(Descriptors.ObsoleteSlice, slice.Type.Locations[0], slice.Type.Name));
                    }
                }

                return;
        }
    }

    // Methods are inspected from their type: the definition part of a partial method carries the attribute.
    private void AnalyzeSlicesMethod(SymbolAnalysisContext context, IMethodSymbol method)
    {
        var attribute = method.GetAttributes().FirstOrDefault(static a =>
            VerticallySymbols.IsCoreType(a.AttributeClass, "RegisterSlicesAttribute"));
        if (attribute is null) return;

        if (SlicesMethodDiscovery.GetShapeProblem(method, context.CancellationToken) is { } problem)
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.WrongShape, method.Locations[0], method.Name, problem));
            return;
        }

        _methods.Add(new SlicesMethodScope(method, SlicesMethodDiscovery.GetNamespaceFilter(attribute)));
    }

    // VERT001: the scan and the generator both throw at startup when two handlers share a service type.
    private void ReportDuplicateHandlers(CompilationAnalysisContext context)
    {
        var groups = _sliceTypes
            .SelectMany(static type => SliceTypeDiscovery.GetHandlerInterfaces(type).Select(contract => (Contract: contract, Type: type)))
            .GroupBy(static pair => pair.Contract, static pair => pair.Type, SymbolEqualityComparer.Default);

        foreach (var group in groups)
        {
            var handlers = group.OrderBy(static t => t.ToDisplayString(), StringComparer.Ordinal).ToList();
            foreach (var duplicate in handlers.Skip(1))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.DuplicateHandler,
                    duplicate.Locations[0],
                    group.Key!.ToDisplayString(),
                    handlers[0].ToDisplayString(),
                    duplicate.ToDisplayString()));
            }
        }
    }

    // VERT006: a command or query nothing in this project handles.
    private void ReportUnhandledRequests(CompilationAnalysisContext context)
    {
        foreach (var request in _requests.Where(r => !_handledRequests.ContainsKey(r.OriginalDefinition)))
        {
            context.ReportDiagnostic(Diagnostic.Create(Descriptors.NoHandler, request.Locations[0], request.Name));
        }
    }

    // VERT002, 003 and 011 for the features and loose types a [RegisterSlices] method covers.
    private void ReportUndiscoverableSlices(CompilationAnalysisContext context)
    {
        foreach (var type in _sliceTypes.Where(IsCoveredBySlicesMethod))
        {
            SliceTypeDiscovery.IsSliceType(type, out var isFeature, out _, out var handlers);
            if (!isFeature && SliceTypeDiscovery.IsOwnedByFeature(type)) continue;

            if (!type.DeclaringSyntaxReferences.Any(reference => SliceTypeDiscovery.IsCandidate(reference.GetSyntax(context.CancellationToken))))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.InheritedContract, type.Locations[0], type.Name, GetFirstContractName(type, isFeature, handlers)));
            }

            var descriptor = SliceTypeDiscovery.GetReferenceProblem(type, handlers) switch
            {
                ReferenceProblem.Inaccessible => Descriptors.TooPrivate,
                ReferenceProblem.Obsolete => Descriptors.ObsoleteSlice,
                _ => null,
            };

            if (descriptor is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(descriptor, type.Locations[0], type.Name));
            }
        }
    }

    // VERT009: a namespace filter under which the method registers nothing.
    private void ReportUnmatchedNamespaces(CompilationAnalysisContext context)
    {
        var registered = _sliceTypes
            .Select(SliceTypeDiscovery.Describe)
            .Where(static t => t is not null && (t.IsFeature || !t.IsOwnedByFeature))
            .ToList();

        foreach (var method in _methods.Where(static m => m.NamespaceFilter is not null))
        {
            if (!registered.Any(t => SlicesMethodDiscovery.IsInScope(t!.Namespace, method.NamespaceFilter)))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Descriptors.NamespaceMatchesNothing, method.Method.Locations[0], method.Method.Name, method.NamespaceFilter));
            }
        }
    }

    private bool IsCoveredBySlicesMethod(INamedTypeSymbol type)
    {
        var ns = TypeDeclarations.GetNamespace(type);
        return _methods.Any(m => SlicesMethodDiscovery.IsInScope(ns, m.NamespaceFilter));
    }

    private static string GetFirstContractName(INamedTypeSymbol type, bool isFeature, List<INamedTypeSymbol> handlers)
    {
        if (isFeature) return "IFeature";

        var contract = handlers.FirstOrDefault() ?? type.AllInterfaces.First(static i =>
            VerticallySymbols.IsCoreType(i, "IValidator`1") || VerticallySymbols.IsCoreType(i, "IAsyncValidator`1"));
        return contract.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
    }

    private sealed record SlicesMethodScope(IMethodSymbol Method, string? NamespaceFilter);
}
