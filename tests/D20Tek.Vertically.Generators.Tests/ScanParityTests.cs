using D20Tek.Vertically.Generators.Tests.Parity;
using D20Tek.Vertically.Generators.Tests.Parity.Widgets;

namespace D20Tek.Vertically.Generators.Tests;

/// <summary>
/// Compares <c>RegisterFromAssembly</c> with the generated <c>[RegisterSlices]</c> methods, built by
/// the real compiler over the slices in the <c>Parity</c> folder (design section 6).
/// </summary>
[TestClass]
public sealed class ScanParityTests
{
    private static Assembly TestAssembly => typeof(ParitySlices).Assembly;

    [TestMethod]
    public void GeneratedMethod_RegistersSameServicesAsScan()
    {
        // Arrange - Act
        var scanned = Registrations.Build(b => Registrations.Scan(b, TestAssembly));
        var generated = Registrations.Build(b => b.AddParitySlices());

        // Assert
        Assert.IsNotEmpty(scanned.Handlers);
        Assert.AreSequenceEqual(scanned.Services, generated.Services);
        Assert.AreSequenceEqual(Registrations.AsGenerated(scanned.Handlers), generated.Handlers);
        Assert.AreSequenceEqual(Registrations.AsGenerated(scanned.Validators), generated.Validators);
    }

    [TestMethod]
    public void GeneratedMethod_ReportsFeatureAndGeneratedSources()
    {
        // Arrange - Act
        var generated = Registrations.Build(b => b.AddParitySlices());

        // Assert
        Assert.Contains(
            h => h.Contains(typeof(CreateWidget.Handler).ToString()) && h.EndsWith("[Feature]", StringComparison.Ordinal),
            generated.Handlers);
        Assert.Contains(
            h => h.Contains(typeof(CountWidgets.Handler).ToString()) && h.EndsWith("[Generated]", StringComparison.Ordinal),
            generated.Handlers);
        Assert.Contains(
            [ExcludeFromCodeCoverage] (v) => v.Contains(typeof(CountWidgets.Validator).ToString()) && v.EndsWith("[Generated]", StringComparison.Ordinal),
            generated.Validators);
    }

    [TestMethod]
    public void GeneratedMethod_TypesNestedInAbstractFeatureOrStruct_AreLooseTypes()
    {
        // Arrange - Act
        var generated = Registrations.Build(b => b.AddParitySlices());

        // Assert
        Assert.Contains(h => h.Contains(typeof(WidgetFeatureBase.SharedHandler).ToString()), generated.Handlers);
        Assert.Contains(h => h.Contains(typeof(WidgetDefaults.Handler).ToString()), generated.Handlers);
    }

    [TestMethod]
    public void AreaAndWholeProjectMethods_Together_MatchWholeProjectAlone()
    {
        // Arrange - Act
        var whole = Registrations.Build(b => b.AddParitySlices());
        var both = Registrations.Build(b => b.AddWidgetSlices().AddParitySlices());

        // Assert
        Assert.AreSequenceEqual(whole.Services, both.Services);
        Assert.AreSequenceEqual(whole.Handlers, both.Handlers);
    }

    [TestMethod]
    public void ScanAndGeneratedMethod_Together_MatchScanAlone()
    {
        // Arrange - Act
        var scanned = Registrations.Build(b => Registrations.Scan(b, TestAssembly));
        var both = Registrations.Build(b => Registrations.Scan(b.AddParitySlices(), TestAssembly));

        // Assert
        Assert.AreSequenceEqual(scanned.Services, both.Services);
    }

    [TestMethod]
    public void AreaMethod_RegistersOnlyItsNamespace()
    {
        // Arrange - Act
        var area = Registrations.Build(b => b.AddWidgetSlices());

        // Assert
        Assert.IsNotEmpty(area.Handlers);
        Assert.IsTrue(area.Handlers.All(h => h.Contains(ParitySlices.AreaNamespace)));
    }

    [TestMethod]
    public async Task GeneratedMethod_ResolvedHandler_Runs()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddVertically(b => b.AddParitySlices());
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider
            .GetRequiredService<IQueryHandler<CountWidgets.Query, int>>()
            .HandleAsync(new CountWidgets.Query(null));

        // Assert
        Assert.IsTrue(result.IsSuccess);
    }

    [TestMethod]
    [DataRow(true, DisplayName = "generated method")]
    [DataRow(false, DisplayName = "scan")]
    public async Task PartialFeature_PrivateHandlerAndValidator_AreRegisteredAndRun(bool useGeneratedMethod)
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddVertically(b =>
        {
            if (useGeneratedMethod) b.AddParitySlices();
            else Registrations.Scan(b, TestAssembly);
        });
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider
            .GetRequiredService<ICommandHandler<ArchiveWidget.Command, bool>>()
            .HandleAsync(new ArchiveWidget.Command(Guid.NewGuid()));

        // Assert
        Assert.IsTrue(result.IsSuccess);
        Assert.HasCount(1, scope.ServiceProvider.GetServices<IValidator<ArchiveWidget.Command>>());
    }
}
