using D20Tek.Vertically.Generators.Discovery;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace D20Tek.Vertically.Generators.Analysis;

/// <summary>
/// VERT010: a reflection-based registration call that a generated method could replace. Reported for
/// <c>RegisterFromAssembly</c> and <c>RegisterFromAssemblies</c> when an argument names this project's
/// assembly as <c>typeof(T).Assembly</c>, and for <c>Behaviors.Add(typeof(X&lt;,&gt;))</c> when
/// <c>X</c> could be passed to <c>[RegisterBehavior]</c>. Arguments it can't see through stay quiet.
/// </summary>
internal static class ReflectionRegistrationAnalysis
{
    public static void Analyze(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod;
        var replacement = method.Name switch
        {
            "RegisterFromAssembly" or "RegisterFromAssemblies"
                when VerticallySymbols.IsRegistrationType(method.ContainingType, "IHandlerRegistrationBuilder") &&
                     ScansThisProject(invocation, context.Compilation) => "[RegisterSlices]",
            "Add"
                when VerticallySymbols.IsRegistrationType(method.ContainingType, "IBehaviorRegistrationBuilder") &&
                     AddsGeneratableBehavior(invocation) => "[RegisterBehavior]",
            _ => null,
        };

        if (replacement is not null)
        {
            var call = method.Name == "Add" ? "Add(Type)" : method.Name;
            context.ReportDiagnostic(Diagnostic.Create(
                Descriptors.ReflectionRegistration, invocation.Syntax.GetLocation(), call, replacement));
        }
    }

    // Looks through conversions and params arrays for typeof(T).Assembly with T declared here.
    private static bool ScansThisProject(IInvocationOperation invocation, Compilation compilation) =>
        invocation.Arguments
            .SelectMany(static a => a.Value.DescendantsAndSelf())
            .OfType<IPropertyReferenceOperation>()
            .Any(p => p.Property.Name == "Assembly" &&
                      p.Instance is ITypeOfOperation typeOf &&
                      SymbolEqualityComparer.Default.Equals(typeOf.TypeOperand.ContainingAssembly, compilation.Assembly));

    // Add(Type) with a typeof argument the generator accepts. Built-in behaviors have their own methods.
    private static bool AddsGeneratableBehavior(IInvocationOperation invocation) =>
        invocation.Arguments.Length == 1 &&
        invocation.Arguments[0].Value is ITypeOfOperation typeOf &&
        typeOf.TypeOperand.ContainingAssembly?.Name != "D20Tek.Vertically" &&
        BehaviorMethodDiscovery.GetBehaviorTypeProblem(typeOf.TypeOperand) is null;
}
