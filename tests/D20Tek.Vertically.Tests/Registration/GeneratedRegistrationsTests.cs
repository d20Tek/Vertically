namespace D20Tek.Vertically.Tests.Registration;

[TestClass]
public sealed class GeneratedRegistrationsTests
{
    [TestMethod]
    public void Run_RegistersHandlerAndValidator_TaggedAsGenerated()
    {
        // Arrange
        var services = new ServiceCollection();
        IVerticallyBuilder? captured = null;

        // Act
        services.AddVertically(b =>
        {
            GeneratedRegistrations.Run(b.Handlers, static handlers => handlers
                .AddCommandHandler<SampleCommandHandler, SampleCommand, string>()
                .AddValidator<SampleCommandValidator>());
            captured = b;
        });
        using var provider = services.BuildServiceProvider();

        // Assert
        Assert.AreEqual(RegistrationSource.Generated, captured!.HandlerRegistrations.Single().Source);
        Assert.AreEqual(RegistrationSource.Generated, captured.ValidatorRegistrations.Single().Source);
        Assert.IsInstanceOfType<SampleCommandHandler>(
            provider.GetRequiredService<ICommandHandler<SampleCommand, string>>());
    }

    [TestMethod]
    public void Run_ManualRegistrationAfterward_TaggedAsManual()
    {
        // Arrange
        var services = new ServiceCollection();
        IVerticallyBuilder? captured = null;

        // Act
        services.AddVertically(b =>
        {
            GeneratedRegistrations.Run(b.Handlers, static handlers =>
                handlers.AddCommandHandler<SampleCommandHandler, SampleCommand, string>());
            b.Handlers.AddCommandHandler<OtherCommandHandler, OtherCommand, int>();
            captured = b;
        });

        // Assert
        var other = captured!.HandlerRegistrations.Single(r => r.RequestType == typeof(OtherCommand));
        Assert.AreEqual(RegistrationSource.Manual, other.Source);
    }

    [TestMethod]
    public void Run_CallbackThrows_RestoresManualSource()
    {
        // Arrange
        var services = new ServiceCollection();
        IVerticallyBuilder? captured = null;

        // Act
        services.AddVertically(b =>
        {
            Assert.ThrowsExactly<InvalidOperationException>([ExcludeFromCodeCoverage]() =>
                GeneratedRegistrations.Run(b.Handlers, [ExcludeFromCodeCoverage] static (_) =>
                    throw new InvalidOperationException("boom")));
            b.Handlers.AddCommandHandler<SampleCommandHandler, SampleCommand, string>();
            captured = b;
        });

        // Assert
        Assert.AreEqual(RegistrationSource.Manual, captured!.HandlerRegistrations.Single().Source);
    }

    [TestMethod]
    public void Run_AddFeatureInsideCallback_FeatureRegistrationsTaggedAsFeature()
    {
        // Arrange
        var services = new ServiceCollection();
        IVerticallyBuilder? captured = null;

        // Act
        services.AddVertically(b =>
        {
            GeneratedRegistrations.Run(b.Handlers, static handlers => handlers
                .AddFeature<TypedFeature>()
                .AddCommandHandler<SampleCommandHandler, SampleCommand, string>());
            captured = b;
        });

        // Assert
        var registrations = captured!.HandlerRegistrations;
        Assert.AreEqual(RegistrationSource.Feature, registrations.Single(r => r.RequestType == typeof(TypedFeature.Command)).Source);
        Assert.AreEqual(RegistrationSource.Generated, registrations.Single(r => r.RequestType == typeof(SampleCommand)).Source);
    }

    [TestMethod]
    public void Run_CalledFromFeatureRegister_KeepsFeatureSource()
    {
        // Arrange
        var services = new ServiceCollection();
        IVerticallyBuilder? captured = null;

        // Act
        services.AddVertically(b =>
        {
            b.Handlers.AddFeature<GeneratedCallingFeature>();
            captured = b;
        });

        // Assert
        var registration = captured!.HandlerRegistrations.Single();
        Assert.AreEqual(typeof(GeneratedCallingFeature.Handler), registration.ImplementationType);
        Assert.AreEqual(RegistrationSource.Feature, registration.Source);
    }

    [TestMethod]
    public void Run_OtherBuilderImplementation_InvokesCallbackWithThatBuilder()
    {
        // Arrange
        var handlers = new FakeHandlerRegistrationBuilder();
        IHandlerRegistrationBuilder? received = null;

        // Act
        GeneratedRegistrations.Run(handlers, h => received = h);

        // Assert
        Assert.AreSame(handlers, received);
    }

    [TestMethod]
    public void Run_NullHandlers_ThrowsArgumentNullException()
    {
        // Act - Assert
        var ex = Assert.ThrowsExactly<ArgumentNullException>([ExcludeFromCodeCoverage]() =>
            GeneratedRegistrations.Run(null!, [ExcludeFromCodeCoverage] static (_) => { }));
        Assert.AreEqual("handlers", ex.ParamName);
    }

    [TestMethod]
    public void Run_NullRegister_ThrowsArgumentNullException()
    {
        // Act - Assert
        var ex = Assert.ThrowsExactly<ArgumentNullException>([ExcludeFromCodeCoverage]() =>
            GeneratedRegistrations.Run(new FakeHandlerRegistrationBuilder(), null!));
        Assert.AreEqual("register", ex.ParamName);
    }

    [TestMethod]
    public void RegisterSlicesAttribute_Namespace_DefaultsToNullAndCanBeSet()
    {
        // Arrange - Act
        var unscoped = new RegisterSlicesAttribute();
        var scoped = new RegisterSlicesAttribute { Namespace = "MyApp.Features.Issues" };

        // Assert
        Assert.IsNull(unscoped.Namespace);
        Assert.AreEqual("MyApp.Features.Issues", scoped.Namespace);
    }

    [TestMethod]
    public void RegisterBehaviorAttribute_KeepsBehaviorType()
    {
        // Arrange - Act
        var attribute = new RegisterBehaviorAttribute(typeof(FirstBehavior<,>));

        // Assert
        Assert.AreEqual(typeof(FirstBehavior<,>), attribute.OpenGenericBehaviorType);
    }
}
