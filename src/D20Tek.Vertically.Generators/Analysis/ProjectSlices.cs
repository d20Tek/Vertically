using System.Collections.Concurrent;
using D20Tek.Vertically.Generators.Discovery;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace D20Tek.Vertically.Generators.Analysis;

/// <summary>
/// What <see cref="SliceAnalyzer"/> learns about one compilation. Types and methods are inspected as
/// they are analyzed; checks that need the whole project run at compilation end. Nothing is reported
/// unless the project opts in to generated registration, with a <c>[RegisterSlices]</c> or
/// <c>[RegisterBehavior]</c> method or a partial feature that leaves <c>Register</c> to the generator.
/// Diagnostics whose own cause is one of those signals are reported at once; the rest wait for
/// compilation end, when every signal is known.
/// </summary>
internal sealed class ProjectSlices
{
    private readonly ConcurrentBag<SlicesMethodScope> _methods = [];
    private readonly ConcurrentBag<IMethodSymbol> _behaviorMethods = [];
    private readonly ConcurrentBag<INamedTypeSymbol> _sliceTypes = [];
    private readonly ConcurrentBag<INamedTypeSymbol> _requests = [];
    private readonly ConcurrentBag<Diagnostic> _obsoleteNestedSlices = [];
    private readonly ConcurrentDictionary<ISymbol, byte> _handledRequests = new(SymbolEqualityComparer.Default);
    private readonly ConcurrentBag<Diagnostic> _deferred = [];
    private int _optedIn;

    private bool IsOptedIn => Volatile.Read(ref _optedIn) == 1;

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
                Defer(Diagnostic.Create(Descriptors.NoFeatureConstructor, type.Locations[0], type.Name));
            }
        }

        AnalyzeGeneratedRegister(context, type);
        foreach (var method in type.GetMembers().OfType<IMethodSymbol>())
        {
            AnalyzeRegistrationMethod(context, method);
        }
    }

    /// <summary>Holds a diagnostic until compilation end, and reports it then only if the project opted in.</summary>
    public void Defer(Diagnostic diagnostic) => _deferred.Add(diagnostic);

    /// <summary>Reports the deferred diagnostics and runs the checks that need every type, if the project opted in.</summary>
    public void Report(CompilationAnalysisContext context)
    {
        if (!IsOptedIn) return;

        foreach (var diagnostic in _deferred)
        {
            context.ReportDiagnostic(diagnostic);
        }

        ReportDuplicateHandlers(context);
        ReportUnhandledRequests(context);

        // A type nested in a partial feature can also be named by a behavior map, so report each once.
        var diagnostics = new HashSet<Diagnostic>(_obsoleteNestedSlices);

        // VERT002, 003, 009 and 011 only matter to types a generated method would name.
        if (!_methods.IsEmpty || !_behaviorMethods.IsEmpty)
        {
            AddUndiscoverableSlices(context, diagnostics);
            ReportUnmatchedNamespaces(context);
        }

        foreach (var diagnostic in diagnostics)
        {
            context.ReportDiagnostic(diagnostic);
        }
    }

    // Partial features get a generated Register; report what it leaves out (VERT005, 008, 011, 012). Such a
    // feature opts the project in, even when a non-partial container stops the generator (VERT012).
    private void AnalyzeGeneratedRegister(SymbolAnalysisContext context, INamedTypeSymbol type)
    {
        switch (FeatureBodyDiscovery.GetRegisterStatus(type, context.CancellationToken))
        {
            case FeatureBodyDiscovery.RegisterStatus.ContainerNotPartial:
                OptIn();
                var container = TypeDeclarations.FindNonPartial(type, context.CancellationToken)!;
                context.ReportDiagnostic(Diagnostic.Create(Descriptors.ContainerNotPartial, type.Locations[0], type.Name, container.Name));
                return;

            case FeatureBodyDiscovery.RegisterStatus.Generated:
                OptIn();
                var slices = FeatureBodyDiscovery.GetNestedSlices(type, context.Compilation, context.CancellationToken);
                if (slices.Count == 0)
                {
                    context.ReportDiagnostic(Diagnostic.Create(Descriptors.NothingToRegister, type.Locations[0], type.Name));
                }

                foreach (var slice in slices)
                {
                    if (slice.Problem == ReferenceProblem.Inaccessible)
                    {
                        Defer(Diagnostic.Create(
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
    // Either attribute opts the project in, even on a method with the wrong shape (VERT007).
    private void AnalyzeRegistrationMethod(SymbolAnalysisContext context, IMethodSymbol method)
    {
        foreach (var attribute in method.GetAttributes())
        {
            if (VerticallySymbols.IsCoreType(attribute.AttributeClass, "RegisterSlicesAttribute"))
            {
                OptIn();
                var problem = SlicesMethodDiscovery.GetShapeProblem(method, context.CancellationToken);
                if (!ReportWrongShape(context, method, "[RegisterSlices]", problem))
                {
                    _methods.Add(new SlicesMethodScope(method, SlicesMethodDiscovery.GetNamespaceFilter(attribute)));
                }
            }
            else if (VerticallySymbols.IsCoreType(attribute.AttributeClass, "RegisterBehaviorAttribute"))
            {
                OptIn();
                var behaviorType = BehaviorMethodDiscovery.GetBehaviorType(attribute);
                var problem = BehaviorMethodDiscovery.GetShapeProblem(method, behaviorType, context.CancellationToken);
                if (!ReportWrongShape(context, method, "[RegisterBehavior]", problem))
                {
                    _behaviorMethods.Add(method);
                }
            }
        }
    }

    // VERT007: the generator leaves a misdeclared method unimplemented.
    private static bool ReportWrongShape(SymbolAnalysisContext context, IMethodSymbol method, string attributeName, string? problem)
    {
        if (problem is null) return false;

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.WrongShape, method.Locations[0], attributeName, method.Name, problem));
        return true;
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

    // VERT002, 003 and 011 for the features and loose types a [RegisterSlices] method covers, and for
    // handlers whose request or result a [RegisterBehavior] method's map can't name.
    private void AddUndiscoverableSlices(CompilationAnalysisContext context, HashSet<Diagnostic> diagnostics)
    {
        var hasBehaviorMethods = !_behaviorMethods.IsEmpty;
        foreach (var type in _sliceTypes)
        {
            SliceTypeDiscovery.IsSliceType(type, out var isFeature, out _, out var handlers);
            var problem = ReferenceProblem.None;
            if (IsRegisteredBySlicesMethod(type, isFeature))
            {
                if (!type.DeclaringSyntaxReferences.Any(reference => SliceTypeDiscovery.IsCandidate(reference.GetSyntax(context.CancellationToken))))
                {
                    diagnostics.Add(Diagnostic.Create(
                        Descriptors.InheritedContract, type.Locations[0], type.Name, GetFirstContractName(type, isFeature, handlers)));
                }

                problem = SliceTypeDiscovery.GetReferenceProblem(type, handlers);
            }

            // A behavior map names the request and result of every handler, wherever it is declared.
            if (hasBehaviorMethods)
            {
                problem = VerticallySymbols.Worst(problem, SliceTypeDiscovery.GetContractProblem(handlers));
            }

            var descriptor = problem switch
            {
                ReferenceProblem.Inaccessible => Descriptors.TooPrivate,
                ReferenceProblem.Obsolete => Descriptors.ObsoleteSlice,
                _ => null,
            };

            if (descriptor is not null)
            {
                diagnostics.Add(Diagnostic.Create(descriptor, type.Locations[0], type.Name));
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

    // Types nested in a feature are registered by the feature, not by the method.
    private bool IsRegisteredBySlicesMethod(INamedTypeSymbol type, bool isFeature) =>
        (isFeature || !SliceTypeDiscovery.IsOwnedByFeature(type)) && IsCoveredBySlicesMethod(type);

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

    private void OptIn() => Volatile.Write(ref _optedIn, 1);

    private sealed record SlicesMethodScope(IMethodSymbol Method, string? NamespaceFilter);
}
