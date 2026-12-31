namespace D20Tek.Vertically.Tests.Registration;

[TestClass]
public sealed class ExcludeFromRegistrationTests
{
    private static Assembly TestAssembly => typeof(SampleFeature).Assembly;

    [TestMethod]
    public void RegisterFromAssembly_ExcludedLooseHandler_IsNotRegistered()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddVertically(b => b.Handlers.RegisterFromAssembly(TestAssembly));

        // Assert
        Assert.DoesNotContain(d => d.ServiceType == typeof(ICommandHandler<ExcludedCommand, string>), services);
        Assert.DoesNotContain(d => d.ServiceType == typeof(ExcludedCommandHandler), services);
    }

    [TestMethod]
    public void RegisterFromAssembly_TypesNestedInExcludedClass_AreNotRegistered()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddVertically(b => b.Handlers.RegisterFromAssembly(TestAssembly));

        // Assert
        Assert.DoesNotContain(d => d.ServiceType == typeof(ICommandHandler<ExcludedSlice.Command, string>), services);
        Assert.DoesNotContain(d => d.ServiceType == typeof(IValidator<ExcludedSlice.Command>), services);
    }

    [TestMethod]
    public void RegisterFromAssembly_ExcludedFeature_IsNotRun()
    {
        // Arrange
        var services = new ServiceCollection();
        IVerticallyBuilder? captured = null;

        // Act
        services.AddVertically(b =>
        {
            b.Handlers.RegisterFromAssembly(TestAssembly);
            captured = b;
        });

        // Assert
        Assert.DoesNotContain(r => r.RequestType == typeof(RepeatedFeature.Command), captured!.HandlerRegistrations);
        Assert.DoesNotContain(r => r.RequestType == typeof(GeneratedCallingFeature.Command), captured.HandlerRegistrations);
    }

    [TestMethod]
    public void ExplicitRegistration_ExcludedHandlerAndFeature_AreStillRegistered()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddVertically(b => b.Handlers
            .AddCommandHandler<ExcludedCommandHandler, ExcludedCommand, string>()
            .AddFeature<RepeatedFeature>());

        // Assert
        Assert.Contains(d => d.ServiceType == typeof(ICommandHandler<ExcludedCommand, string>), services);
        Assert.Contains(d => d.ServiceType == typeof(ICommandHandler<RepeatedFeature.Command, string>), services);
    }

    [TestMethod]
    public void IsExcludedFromRegistration_MarkedNestedAndUnmarkedTypes_ReturnsExpected()
    {
        // Act - Assert
        Assert.IsTrue(HandlerTypeInspector.IsExcludedFromRegistration(typeof(ExcludedCommandHandler)));
        Assert.IsTrue(HandlerTypeInspector.IsExcludedFromRegistration(typeof(ExcludedSlice.Handler)));
        Assert.IsFalse(HandlerTypeInspector.IsExcludedFromRegistration(typeof(SampleCommandHandler)));
        Assert.IsFalse(HandlerTypeInspector.IsExcludedFromRegistration(typeof(SampleFeature.Handler)));
    }
}
