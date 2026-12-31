using System.Collections.Immutable;
using D20Tek.Vertically.Generators.Analysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace D20Tek.Vertically.Generators;

/// <summary>
/// Reports slices that registration would miss or reject: duplicate handlers, types the generator
/// can't find or name, features without a usable constructor, nested types a feature never
/// registers, and misdeclared <c>[RegisterSlices]</c> methods. It shares its rules with
/// <see cref="VerticallyGenerator"/>, so every type the generator skips is explained here.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SliceAnalyzer : DiagnosticAnalyzer
{
    /// <inheritdoc />
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => Descriptors.All;

    /// <inheritdoc />
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            var project = new ProjectSlices();
            start.RegisterSymbolAction(project.AnalyzeType, SymbolKind.NamedType);
            start.RegisterOperationBlockAction(HandWrittenRegisterAnalysis.Analyze);
            start.RegisterCompilationEndAction(project.Report);
        });
    }
}
