namespace D20Tek.Vertically.Generators.Tests;

[TestClass]
public sealed class GeneratorCachingTests
{
    private static readonly string[] TrackedSteps =
    [
        VerticallyGenerator.TrackingNames.SliceTypes,
        VerticallyGenerator.TrackingNames.AllSliceTypes,
        VerticallyGenerator.TrackingNames.SlicesMethods,
        VerticallyGenerator.TrackingNames.FeatureBodies,
        VerticallyGenerator.TrackingNames.BehaviorMethods,
    ];

    [TestMethod]
    public void EditHandlerMethodBody_EveryStepIsCachedOrUnchanged()
    {
        // Arrange
        var compilation = GeneratorHarness.CreateCompilation([Sources.AppSlices, Sources.MixedSlices, Sources.PartialFeature, Sources.AppBehaviors]);
        var edited = ReplaceTree(compilation, 2, text => text.Replace(
            "Result<string>.Success(command.Title)",
            "Result<string>.Success(command.Title + \"!\")"));

        // Act
        var result = RunTwice(compilation, edited);

        // Assert
        AssertAllCachedOrUnchanged(result);
    }

    [TestMethod]
    public void EditPartialFeatureHandlerBody_EveryStepIsCachedOrUnchanged()
    {
        // Arrange
        var compilation = GeneratorHarness.CreateCompilation([Sources.AppSlices, Sources.MixedSlices, Sources.PartialFeature, Sources.AppBehaviors]);
        var edited = ReplaceTree(compilation, 3, text => text.Replace("command.Id > 0", "command.Id >= 0"));

        // Act
        var result = RunTwice(compilation, edited);

        // Assert
        AssertAllCachedOrUnchanged(result);
    }

    [TestMethod]
    public void AddUnrelatedFile_EveryStepIsCachedOrUnchanged()
    {
        // Arrange
        var compilation = GeneratorHarness.CreateCompilation([Sources.AppSlices, Sources.MixedSlices, Sources.PartialFeature, Sources.AppBehaviors]);
        var edited = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(
            "namespace App { public sealed class Unrelated { public int Value { get; set; } } }",
            GeneratorHarness.ParseOptions));

        // Act
        var result = RunTwice(compilation, edited);

        // Assert
        AssertAllCachedOrUnchanged(result);
    }

    [TestMethod]
    [ExcludeFromCodeCoverage]
    public void NotOptedIn_EditHandlerMethodBody_NoStepDescribesAnything()
    {
        // Arrange
        var compilation = GeneratorHarness.CreateCompilation([Sources.MixedSlices]);
        var edited = ReplaceTree(compilation, 1, text => text.Replace(
            "Result<string>.Success(command.Title)",
            "Result<string>.Success(command.Title + \"!\")"));

        // Act
        var result = RunTwice(compilation, edited);

        // Assert - with no [RegisterSlices] method, the driver never asks for the slice types, so a
        // project that hasn't opted in pays for the syntax filters only.
        Assert.IsEmpty(result.TrackedSteps.SelectMany(s => s.Value).SelectMany(s => s.Outputs));
        Assert.IsEmpty(result.GeneratedSources);
    }

    [TestMethod]
    public void NotOptedIn_AddRegisterSlicesMethod_EmitsOutput()
    {
        // Arrange
        var compilation = GeneratorHarness.CreateCompilation([Sources.MixedSlices]);
        var edited = compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText(Sources.AppSlices, GeneratorHarness.ParseOptions));

        // Act
        var result = RunTwice(compilation, edited);

        // Assert
        Assert.AreEqual("App.AppSlices.AddAppSlices.g.cs", result.GeneratedSources.Single().HintName);
    }

    [TestMethod]
    public void ChangeHandlerResultType_RegeneratesOutput()
    {
        // Arrange - the control case, so a pass above means the cache really is in use.
        var compilation = GeneratorHarness.CreateCompilation([Sources.AppSlices, Sources.MixedSlices, Sources.PartialFeature, Sources.AppBehaviors]);
        var edited = ReplaceTree(compilation, 2, text => text
            .Replace("IQuery<string>", "IQuery<long>")
            .Replace("IQueryHandler<RecordQuery, string>", "IQueryHandler<RecordQuery, long>")
            .Replace("Task<Result<string>> HandleAsync(RecordQuery", "Task<Result<long>> HandleAsync(RecordQuery")
            .Replace("Result<string>.Success(query.Id.ToString())", "Result<long>.Success(query.Id)"));

        // Act
        var result = RunTwice(compilation, edited);

        // Assert
        Assert.AreEqual(
            IncrementalStepRunReason.Modified,
            result.TrackedSteps[VerticallyGenerator.TrackingNames.AllSliceTypes].Single().Outputs.Single().Reason);
        Assert.Contains(
            o => o.Reason == IncrementalStepRunReason.Modified,
            result.TrackedOutputSteps.SelectMany(s => s.Value).SelectMany(s => s.Outputs));
        var slicesMethod = result.GeneratedSources.Single(s => s.HintName == "App.AppSlices.AddAppSlices.g.cs");
        Assert.Contains("global::App.Reports.RecordQuery, long>", slicesMethod.SourceText.ToString());
        Assert.Contains(
            o => o.Reason == IncrementalStepRunReason.Modified,
            result.TrackedSteps[VerticallyGenerator.TrackingNames.BehaviorMethods].SelectMany(s => s.Outputs));
        var behaviorMethod = result.GeneratedSources.Single(s => s.HintName == "App.AppBehaviors.AddRetry.g.cs");
        Assert.Contains("global::App.Reports.RecordQuery, long>()", behaviorMethod.SourceText.ToString());
    }

    private static CSharpCompilation ReplaceTree(CSharpCompilation compilation, int index, Func<string, string> edit)
    {
        var tree = compilation.SyntaxTrees[index];
        var text = tree.GetText().ToString();
        var changed = edit(text);
        Assert.AreNotEqual(text, changed, "The edit did not change the source.");
        return compilation.ReplaceSyntaxTree(tree, tree.WithChangedText(Microsoft.CodeAnalysis.Text.SourceText.From(changed)));
    }

    private static GeneratorRunResult RunTwice(CSharpCompilation first, CSharpCompilation second)
    {
        var driver = GeneratorHarness.CreateDriver(trackSteps: true).RunGenerators(first);
        return driver.RunGenerators(second).GetRunResult().Results.Single();
    }

    [ExcludeFromCodeCoverage]
    private static void AssertAllCachedOrUnchanged(GeneratorRunResult result)
    {
        foreach (var step in TrackedSteps)
        {
            Assert.IsTrue(result.TrackedSteps.ContainsKey(step), $"Step '{step}' was not tracked.");
            foreach (var output in result.TrackedSteps[step].SelectMany(s => s.Outputs))
            {
                Assert.IsTrue(IsCachedOrUnchanged(output.Reason), $"Step '{step}' output was {output.Reason}.");
            }
        }

        foreach (var output in result.TrackedOutputSteps.SelectMany(s => s.Value).SelectMany(s => s.Outputs))
        {
            Assert.IsTrue(IsCachedOrUnchanged(output.Reason), $"Source output was {output.Reason}.");
        }

        foreach (var step in result.TrackedSteps.SelectMany(s => s.Value))
        {
            foreach (var (value, _) in step.Outputs)
            {
                AssertHoldsNoRoslynObjects(value);
            }
        }
    }

    [ExcludeFromCodeCoverage]
    private static bool IsCachedOrUnchanged(IncrementalStepRunReason reason) =>
        reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged;

    // Our models must never hold symbols, syntax, or compilations, or caching silently breaks.
    [ExcludeFromCodeCoverage]
    private static void AssertHoldsNoRoslynObjects(object? value)
    {
        if (value is null || value.GetType().Namespace?.StartsWith("D20Tek.Vertically.Generators", StringComparison.Ordinal) != true)
        {
            return;
        }

        foreach (var property in value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var type = property.PropertyType;
            Assert.IsFalse(
                typeof(ISymbol).IsAssignableFrom(type) ||
                typeof(SyntaxNode).IsAssignableFrom(type) ||
                typeof(Compilation).IsAssignableFrom(type) ||
                type == typeof(Location),
                $"{value.GetType().Name}.{property.Name} holds a Roslyn object.");
        }
    }
}
