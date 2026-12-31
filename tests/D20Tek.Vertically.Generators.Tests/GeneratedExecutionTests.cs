namespace D20Tek.Vertically.Generators.Tests;

/// <summary>Runs generated code from in-memory compilations against the real registration builder.</summary>
[TestClass]
public sealed class GeneratedExecutionTests
{
    [TestMethod]
    public void MixedSlices_GeneratedMethod_RegistersSameServicesAsScan()
    {
        // Arrange
        var output = GeneratorHarness.Run(Sources.AppSlices, Sources.MixedSlices);
        var assembly = GeneratorHarness.LoadAssembly(output.Compilation);

        // Act
        var scanned = Registrations.Build(b => Registrations.Scan(b, assembly));
        var generated = Registrations.Build(b => Registrations.Invoke(assembly, "App.AppSlices", "AddAppSlices", b));

        // Assert
        Assert.AreSequenceEqual(scanned.Services, generated.Services);
        Assert.AreSequenceEqual(Registrations.AsGenerated(scanned.Handlers), generated.Handlers);
        Assert.AreSequenceEqual(Registrations.AsGenerated(scanned.Validators), generated.Validators);
    }

    [TestMethod]
    public void TwoHandlersForOneRequest_ThrowsAtStartup_LikeScan()
    {
        // Arrange
        var slices =
            $$"""
            namespace App
            {
                public sealed record Ping(int Id) : ICommand<int>;

                {{Sources.CommandHandler("FirstHandler", "Ping", "int")}}
                {{Sources.CommandHandler("SecondHandler", "Ping", "int")}}
            }
            """;
        var output = GeneratorHarness.Run(Sources.AppSlices, slices);
        var assembly = GeneratorHarness.LoadAssembly(output.Compilation);

        // Act - Assert
        var generated = Assert.ThrowsExactly<InvalidOperationException>([ExcludeFromCodeCoverage] () =>
            Registrations.Build(b => Registrations.Invoke(assembly, "App.AppSlices", "AddAppSlices", b)));
        Assert.ThrowsExactly<InvalidOperationException>([ExcludeFromCodeCoverage] () =>
            Registrations.Build(b => Registrations.Scan(b, assembly)));
        Assert.Contains("Only one handler may be registered per request type", generated.Message);
    }

    [TestMethod]
    public void GeneratedBehavior_RegistersSameServicesAsAddType()
    {
        // Arrange
        var output = GeneratorHarness.Run(Sources.AppSlices, Sources.AppBehaviors, Sources.MixedSlices, Sources.PartialFeature);
        var assembly = GeneratorHarness.LoadAssembly(output.Compilation);
        var retry = assembly.GetType("App.Retry`2", throwOnError: true)!;

        // Act
        var reflected = Registrations.Build(b =>
        {
            Registrations.AddOpenGeneric(b, retry);
            Registrations.Invoke(assembly, "App.AppSlices", "AddAppSlices", b);
        });
        var generated = Registrations.Build(b =>
        {
            Registrations.Invoke(assembly, "App.AppBehaviors", "AddRetry", b.Behaviors);
            Registrations.Invoke(assembly, "App.AppSlices", "AddAppSlices", b);
        });

        // Assert
        Assert.Contains(s => s.StartsWith("App.Retry`2[App.Archive.ArchiveIssue+Command,System.Boolean]", StringComparison.Ordinal), generated.Services);
        Assert.AreSequenceEqual(reflected.Services, generated.Services);
    }

    [TestMethod]
    public void GeneratedBehavior_ConstrainedToCommands_IsSkippedForQueries()
    {
        // Arrange
        var output = GeneratorHarness.Run(Sources.AppSlices, Sources.AppBehaviors, Sources.MixedSlices);
        var assembly = GeneratorHarness.LoadAssembly(output.Compilation);

        // Act
        var generated = Registrations.Build(b =>
        {
            Registrations.Invoke(assembly, "App.AppBehaviors", "AddCommandsOnly", b.Behaviors);
            Registrations.Invoke(assembly, "App.AppSlices", "AddAppSlices", b);
        });

        // Assert
        var behaviors = generated.Services.Where(s => s.StartsWith("App.CommandsOnly`2", StringComparison.Ordinal)).ToArray();
        Assert.AreSequenceEqual(
            [
                "App.CommandsOnly`2[App.Issues.CreateIssue+Command,System.String] -> App.CommandsOnly`2[App.Issues.CreateIssue+Command,System.String] (Singleton)",
                "App.CommandsOnly`2[App.Reports.AuditCommand,System.String] -> App.CommandsOnly`2[App.Reports.AuditCommand,System.String] (Singleton)",
            ],
            behaviors);
    }
}
