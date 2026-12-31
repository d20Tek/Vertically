namespace D20Tek.Vertically.Tests.Registration;

[TestClass]
public sealed class FeatureRunOnceTests
{
    private static Assembly TestAssembly => typeof(SampleFeature).Assembly;

    [TestMethod]
    public void AddFeature_SameFeatureTwice_RunsRegisterOnce()
    {
        // Arrange
        var services = new ServiceCollection();
        IVerticallyBuilder? captured = null;

        // Act
        services.AddVertically(b =>
        {
            b.Handlers.AddFeature<RepeatedFeature>().AddFeature<RepeatedFeature>();
            captured = b;
        });

        // Assert
        var builder = (VerticallyBuilder)captured!;
        Assert.HasCount(1, builder.HandlerRegistrationAttempts);
        var entries = builder.GetBehaviorEntriesFor(builder.InternalHandlerRegistrations.Single());
        Assert.HasCount(1, entries, "The feature's per-handler behavior should be applied once.");
    }

    [TestMethod]
    public void AddFeature_ThenScanFindsSameFeature_RunsRegisterOnce()
    {
        // Arrange
        var services = new ServiceCollection();
        IVerticallyBuilder? captured = null;

        // Act
        services.AddVertically(b =>
        {
            b.Handlers.AddFeature<SampleFeature>();
            b.Handlers.RegisterFromAssembly(TestAssembly);
            captured = b;
        });

        // Assert
        AssertSampleFeatureRanOnce((VerticallyBuilder)captured!);
    }

    [TestMethod]
    public void Scan_ThenAddFeatureForScannedFeature_RunsRegisterOnce()
    {
        // Arrange
        var services = new ServiceCollection();
        IVerticallyBuilder? captured = null;

        // Act
        services.AddVertically(b =>
        {
            b.Handlers.RegisterFromAssembly(TestAssembly);
            b.Handlers.AddFeature<SampleFeature>();
            captured = b;
        });

        // Assert
        AssertSampleFeatureRanOnce((VerticallyBuilder)captured!);
    }

    [TestMethod]
    public void AddFeature_SeparateAddVerticallyCalls_EachRunsRegister()
    {
        // Arrange
        var first = new ServiceCollection();
        var second = new ServiceCollection();

        // Act
        first.AddVertically(b => b.Handlers.AddFeature<RepeatedFeature>());
        second.AddVertically(b => b.Handlers.AddFeature<RepeatedFeature>());

        // Assert
        Assert.Contains(d => d.ServiceType == typeof(RepeatedFeature.Handler), first);
        Assert.Contains(d => d.ServiceType == typeof(RepeatedFeature.Handler), second);
    }

    private static void AssertSampleFeatureRanOnce(VerticallyBuilder builder)
    {
        var attempts = builder.HandlerRegistrationAttempts
            .Where(r => r.RequestType == typeof(SampleFeature.Command))
            .ToArray();
        Assert.HasCount(1, attempts);

        var registration = builder.InternalHandlerRegistrations.Single(r => r.RequestType == typeof(SampleFeature.Command));
        Assert.HasCount(1, builder.GetBehaviorEntriesFor(registration), "The feature's per-handler behavior should be applied once.");
    }
}
