using Microsoft.CodeAnalysis.Diagnostics;

namespace D20Tek.Vertically.Generators.Tests.Infrastructure;

/// <summary>Builds in-memory compilations, runs the generator over them, and checks the result.</summary>
[ExcludeFromCodeCoverage]
internal static class GeneratorHarness
{
    private const string SharedUsings =
        """
        global using System;
        global using System.Collections.Generic;
        global using System.Threading;
        global using System.Threading.Tasks;
        global using D20Tek.Functional;
        global using D20Tek.Vertically;
        global using D20Tek.Vertically.Pipeline;
        global using D20Tek.Vertically.Registration;
        """;

    private static readonly Lazy<MetadataReference[]> References = new(LoadReferences);

    // The project's Snapshots folder, recorded at build time (see the project file).
    private static readonly string SnapshotDirectory = typeof(GeneratorHarness).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(a => a.Key == "SnapshotDirectory")
        .Value!;

    public static CSharpParseOptions ParseOptions { get; } = new(LanguageVersion.Latest);

    public static CSharpCompilation CreateCompilation(
        IEnumerable<string> sources,
        NullableContextOptions nullable = NullableContextOptions.Enable) =>
        CSharpCompilation.Create(
            "GeneratorInput",
            [CSharpSyntaxTree.ParseText(SharedUsings, ParseOptions, "GlobalUsings.cs"),
             .. sources.Select((source, index) => CSharpSyntaxTree.ParseText(source, ParseOptions, $"Source{index}.cs"))],
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: nullable));

    public static GeneratorDriver CreateDriver(bool trackSteps = false) =>
        CSharpGeneratorDriver.Create(
            [new VerticallyGenerator().AsSourceGenerator()],
            parseOptions: ParseOptions,
            driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackSteps));

    /// <summary>Runs the generator and returns the generated files and the updated compilation.</summary>
    public static GeneratorOutput Run(params string[] sources) =>
        Run(CreateCompilation(sources));

    public static GeneratorOutput Run(CSharpCompilation compilation)
    {
        CreateDriver()
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var generatorDiagnostics);
        Assert.IsEmpty(generatorDiagnostics, "The generator reported diagnostics.");

        var generated = output.SyntaxTrees
            .Skip(compilation.SyntaxTrees.Length)
            .ToDictionary(t => Path.GetFileName(t.FilePath), t => t.GetText().ToString());
        return new GeneratorOutput(generated, output);
    }

    /// <summary>
    /// Runs the generator, then <see cref="SliceAnalyzer"/> over the result, the way a build does, and
    /// returns the analyzer's diagnostics as <c>"ID: message"</c> in source order. Compiler errors fail
    /// the test unless <paramref name="allowCompilerErrors"/> is set, so a quiet result can't come from
    /// code that didn't compile. The analyzer reports nothing for a project that hasn't opted in, so
    /// unless <paramref name="optIn"/> is false, <see cref="Sources.OptInSignal"/> is added; otherwise a
    /// quiet result could come from the gate rather than the rule under test.
    /// </summary>
    public static async Task<string[]> AnalyzeAsync(string source, bool allowCompilerErrors = false, bool optIn = true)
    {
        var output = optIn ? Run(source, Sources.OptInSignal) : Run(source);
        if (!allowCompilerErrors)
        {
            var errors = output.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors.Select(e => e.ToString())));
        }

        var exceptions = new List<Exception>();
        var analyzers = output.Compilation.WithAnalyzers(
            [new SliceAnalyzer()],
            new CompilationWithAnalyzersOptions(
                new AnalyzerOptions([]),
                (exception, _, _) => exceptions.Add(exception),
                concurrentAnalysis: true,
                logAnalyzerExecutionTime: false));
        var diagnostics = await analyzers.GetAnalyzerDiagnosticsAsync();
        Assert.IsEmpty(exceptions, string.Join(Environment.NewLine, exceptions));

        return [.. diagnostics
            .OrderBy(d => d.Location.SourceTree?.FilePath, StringComparer.Ordinal)
            .ThenBy(d => d.Location.SourceSpan.Start)
            .ThenBy(d => d.Id, StringComparer.Ordinal)
            .Select(d => $"{d.Id}: {d.GetMessage(System.Globalization.CultureInfo.InvariantCulture)}")];
    }

    /// <summary>Asserts the compilation, including generated code, has no warnings or errors.</summary>
    public static void AssertCompilesCleanly(Compilation compilation)
    {
        var problems = compilation.GetDiagnostics()
            .Where(d => d.Severity >= DiagnosticSeverity.Warning)
            .Select(d => d.ToString())
            .ToArray();
        Assert.IsEmpty(problems, string.Join(Environment.NewLine, problems));
    }

    /// <summary>
    /// Asserts the generated files have no warnings or errors, for inputs whose own code is
    /// expected to warn (for example, code that uses an obsolete type).
    /// </summary>
    public static void AssertGeneratedCodeCompilesCleanly(Compilation compilation)
    {
        var problems = compilation.GetDiagnostics()
            .Where(d => d.Severity >= DiagnosticSeverity.Warning &&
                        d.Location.SourceTree?.FilePath.EndsWith(".g.cs", StringComparison.Ordinal) == true)
            .Select(d => d.ToString())
            .ToArray();
        Assert.IsEmpty(problems, string.Join(Environment.NewLine, problems));
    }

    /// <summary>Emits the compilation and loads it, so tests can run generated code.</summary>
    public static Assembly LoadAssembly(Compilation compilation)
    {
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        Assert.IsTrue(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        return Assembly.Load(stream.ToArray());
    }

    /// <summary>
    /// Compares generated text with a checked-in snapshot under <c>Snapshots/</c>. A missing snapshot,
    /// or <c>VERTICALLY_UPDATE_SNAPSHOTS=1</c>, writes the file for review; a missing one also fails.
    /// </summary>
    public static void VerifySnapshot(string actual, string snapshotName)
    {
        var path = Path.Combine(SnapshotDirectory, snapshotName + ".g.cs");
        var normalized = NormalizeVersion(actual).ReplaceLineEndings("\n");
        var exists = File.Exists(path);

        if (!exists || Environment.GetEnvironmentVariable("VERTICALLY_UPDATE_SNAPSHOTS") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, normalized);
            Assert.IsTrue(exists, $"Snapshot '{snapshotName}' was created at {path}. Review it and run the tests again.");
            return;
        }

        Assert.AreEqual(File.ReadAllText(path).ReplaceLineEndings("\n"), normalized);
    }

    // The release build stamps the generator version into the output, so snapshots use a placeholder.
    private static string NormalizeVersion(string text) =>
        text.Replace(
            $"\"D20Tek.Vertically.Generators\", \"{typeof(VerticallyGenerator).Assembly.GetName().Version}\"",
            "\"D20Tek.Vertically.Generators\", \"{version}\"");

    private static MetadataReference[] LoadReferences()
    {
        var testAssembly = Path.GetFileName(typeof(GeneratorHarness).Assembly.Location);
        return [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => !string.Equals(Path.GetFileName(path), testAssembly, StringComparison.OrdinalIgnoreCase))
            .Select(path => MetadataReference.CreateFromFile(path))];
    }
}

/// <summary>Generated files keyed by hint name, and the compilation that includes them.</summary>
internal sealed record GeneratorOutput(IReadOnlyDictionary<string, string> Files, Compilation Compilation)
{
    public string Single() => Files.Values.Single();
}
