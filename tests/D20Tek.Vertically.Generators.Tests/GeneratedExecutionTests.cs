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
}
