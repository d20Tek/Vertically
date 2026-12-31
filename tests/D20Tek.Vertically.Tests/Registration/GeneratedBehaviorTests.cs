namespace D20Tek.Vertically.Tests.Registration;

[TestClass]
public sealed class GeneratedBehaviorTests
{
    [TestInitialize]
    public void Initialize() => ExecutionLog.Clear();

    [TestMethod]
    public async Task AddBehavior_MappedRequest_WrapsHandler()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddVertically(b =>
        {
            b.Handlers.AddCommandHandler<OrderingCommandHandler, OrderingCommand, string>();
            GeneratedRegistrations.AddBehavior(b.Behaviors, typeof(FirstBehavior<,>), static map => map
                .Add<FirstBehavior<OrderingCommand, string>, OrderingCommand, string>());
        });
        using var provider = services.BuildServiceProvider();
        var handler = provider.GetRequiredService<ICommandHandler<OrderingCommand, string>>();

        // Act
        await handler.HandleAsync(new OrderingCommand("x"), CancellationToken.None);

        // Assert
        Assert.AreSequenceEqual(["First:before", "Handler", "First:after"], [.. ExecutionLog.Entries]);
        Assert.Contains(
            d => d.ServiceType == typeof(FirstBehavior<OrderingCommand, string>) && d.Lifetime == ServiceLifetime.Singleton,
            services);
    }

    [TestMethod]
    public async Task AddBehavior_SkippedRequest_RunsHandlerWithoutBehavior()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddVertically(b =>
        {
            b.Handlers.AddQueryHandler<OrderingQueryHandler, OrderingQuery, string>();
            GeneratedRegistrations.AddBehavior(b.Behaviors, typeof(FirstBehavior<,>), static map => map
                .Skip<OrderingQuery, string>());
            b.Behaviors.Add<SecondBehavior<OrderingQuery, string>>();
        });
        using var provider = services.BuildServiceProvider();
        var handler = provider.GetRequiredService<IQueryHandler<OrderingQuery, string>>();

        // Act
        await handler.HandleAsync(new OrderingQuery("x"), CancellationToken.None);

        // Assert
        Assert.AreSequenceEqual(["Second:before", "Handler", "Second:after"], [.. ExecutionLog.Entries]);
    }

    [TestMethod]
    public void AddBehavior_RequestWithNoEntry_ThrowsNamingBehaviorAndRequest()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        var exception = Assert.ThrowsExactly<InvalidOperationException>([ExcludeFromCodeCoverage] () =>
            services.AddVertically(b =>
            {
                b.Handlers.AddCommandHandler<OrderingCommandHandler, OrderingCommand, string>();
                GeneratedRegistrations.AddBehavior(b.Behaviors, typeof(FirstBehavior<,>), static map => map
                    .Add<FirstBehavior<OrderingQuery, string>, OrderingQuery, string>());
            }));

        // Assert
        Assert.Contains(typeof(FirstBehavior<,>).ToString(), exception.Message);
        Assert.Contains(typeof(OrderingCommand).ToString(), exception.Message);
        Assert.Contains("[RegisterBehavior]", exception.Message);
    }

    [TestMethod]
    public async Task AddBehavior_SecondMapForSameBehavior_MergesAndKeepsFirstPosition()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddVertically(b =>
        {
            b.Handlers
                .AddCommandHandler<OrderingCommandHandler, OrderingCommand, string>()
                .AddQueryHandler<OrderingQueryHandler, OrderingQuery, string>();
            GeneratedRegistrations.AddBehavior(b.Behaviors, typeof(FirstBehavior<,>), static map => map
                .Add<FirstBehavior<OrderingCommand, string>, OrderingCommand, string>());
            b.Behaviors.Add(typeof(SecondBehavior<,>));
            GeneratedRegistrations.AddBehavior(b.Behaviors, typeof(FirstBehavior<,>), static map => map
                .Add<FirstBehavior<OrderingQuery, string>, OrderingQuery, string>());
        });
        using var provider = services.BuildServiceProvider();

        // Act
        await provider.GetRequiredService<ICommandHandler<OrderingCommand, string>>().HandleAsync(new OrderingCommand("x"), CancellationToken.None);
        await provider.GetRequiredService<IQueryHandler<OrderingQuery, string>>().HandleAsync(new OrderingQuery("x"), CancellationToken.None);

        // Assert
        string[] expected = ["First:before", "Second:before", "Handler", "Second:after", "First:after"];
        Assert.AreSequenceEqual([.. expected, .. expected], [.. ExecutionLog.Entries]);
    }

    [TestMethod]
    public async Task AddBehavior_AfterAddType_IsIgnored()
    {
        // Arrange - the reflection form already covers every request, including unmapped ones.
        var services = new ServiceCollection();
        services.AddVertically(b =>
        {
            b.Handlers.AddCommandHandler<OrderingCommandHandler, OrderingCommand, string>();
            b.Behaviors.Add(typeof(FirstBehavior<,>));
            GeneratedRegistrations.AddBehavior(b.Behaviors, typeof(FirstBehavior<,>), static map => map
                .Skip<OrderingCommand, string>());
        });
        using var provider = services.BuildServiceProvider();

        // Act
        await provider.GetRequiredService<ICommandHandler<OrderingCommand, string>>().HandleAsync(new OrderingCommand("x"), CancellationToken.None);

        // Assert
        Assert.AreSequenceEqual(["First:before", "Handler", "First:after"], [.. ExecutionLog.Entries]);
    }

    [TestMethod]
    public async Task AddType_AfterAddBehavior_ReplacesGeneratedFormInPlace()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddVertically(b =>
        {
            b.Handlers.AddCommandHandler<OrderingCommandHandler, OrderingCommand, string>();
            GeneratedRegistrations.AddBehavior(b.Behaviors, typeof(FirstBehavior<,>), static map => map
                .Skip<OrderingCommand, string>());
            b.Behaviors.Add(typeof(SecondBehavior<,>));
            b.Behaviors.Add(typeof(FirstBehavior<,>));
        });
        using var provider = services.BuildServiceProvider();

        // Act
        await provider.GetRequiredService<ICommandHandler<OrderingCommand, string>>().HandleAsync(new OrderingCommand("x"), CancellationToken.None);

        // Assert
        Assert.AreSequenceEqual(
            ["First:before", "Second:before", "Handler", "Second:after", "First:after"],
            [.. ExecutionLog.Entries]);
    }

    [TestMethod]
    public async Task InsertBefore_GeneratedBehavior_UsesOpenGenericAsAnchor()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddVertically(b =>
        {
            b.Handlers.AddCommandHandler<OrderingCommandHandler, OrderingCommand, string>();
            GeneratedRegistrations.AddBehavior(b.Behaviors, typeof(FirstBehavior<,>), static map => map
                .Add<FirstBehavior<OrderingCommand, string>, OrderingCommand, string>());
            b.ForCommand<OrderingCommand>()
                .InsertBefore(typeof(FirstBehavior<,>))
                .Add<SecondBehavior<OrderingCommand, string>>();
        });
        using var provider = services.BuildServiceProvider();

        // Act
        await provider.GetRequiredService<ICommandHandler<OrderingCommand, string>>().HandleAsync(new OrderingCommand("x"), CancellationToken.None);

        // Assert
        Assert.AreSequenceEqual(
            ["Second:before", "First:before", "Handler", "First:after", "Second:after"],
            [.. ExecutionLog.Entries]);
    }

    [TestMethod]
    public void AddBehavior_ScopedBehavior_RegisteredScoped()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddVertically(b =>
        {
            b.Handlers.AddCommandHandler<OrderingCommandHandler, OrderingCommand, string>();
            GeneratedRegistrations.AddBehavior(b.Behaviors, typeof(ScopedRecordingBehavior<,>), static map => map
                .Add<ScopedRecordingBehavior<OrderingCommand, string>, OrderingCommand, string>());
        });

        // Assert
        Assert.Contains(
            d => d.ServiceType == typeof(ScopedRecordingBehavior<OrderingCommand, string>) && d.Lifetime == ServiceLifetime.Scoped,
            services);
    }

    [TestMethod]
    public void AddBehavior_OtherBuilderImplementation_ThrowsArgumentException()
    {
        // Arrange
        var behaviors = new ForeignBehaviorBuilder();

        // Act
        var exception = Assert.ThrowsExactly<ArgumentException>([ExcludeFromCodeCoverage] () =>
            GeneratedRegistrations.AddBehavior(behaviors, typeof(FirstBehavior<,>), [ExcludeFromCodeCoverage] static (_) => { }));

        // Assert
        Assert.AreEqual("behaviors", exception.ParamName);
    }

    [TestMethod]
    public void AddBehavior_NullArguments_ThrowArgumentNullException()
    {
        // Arrange
        var behaviors = new ForeignBehaviorBuilder();
        Action<GeneratedBehaviorMap> configure = [ExcludeFromCodeCoverage] static (_) => { };

        // Act - Assert
        Assert.ThrowsExactly<ArgumentNullException>([ExcludeFromCodeCoverage] () =>
            GeneratedRegistrations.AddBehavior(null!, typeof(FirstBehavior<,>), configure));
        Assert.ThrowsExactly<ArgumentNullException>([ExcludeFromCodeCoverage] () =>
            GeneratedRegistrations.AddBehavior(behaviors, null!, configure));
        Assert.ThrowsExactly<ArgumentNullException>([ExcludeFromCodeCoverage] () =>
            GeneratedRegistrations.AddBehavior(behaviors, typeof(FirstBehavior<,>), null!));
    }

    public sealed class ScopedRecordingBehavior<TRequest, TResult> : RecordingBehaviorBase<TRequest, TResult>, IScopedBehavior
        where TRequest : notnull
        where TResult : notnull
    {
        [ExcludeFromCodeCoverage]
        protected override string Name => "Scoped";
    }

    [ExcludeFromCodeCoverage]
    private sealed class ForeignBehaviorBuilder : IBehaviorRegistrationBuilder
    {
        [RequiresUnreferencedCode("Test double.")]
        [RequiresDynamicCode("Test double.")]
        public IBehaviorRegistrationBuilder Add(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.Interfaces)] Type openGenericBehaviorType) => this;

        public IBehaviorRegistrationBuilder Add<
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.Interfaces)] TBehavior>()
            where TBehavior : class => this;

        public IBehaviorRegistrationBuilder AddLogging() => this;

        public IBehaviorRegistrationBuilder AddTiming() => this;

        public IBehaviorRegistrationBuilder AddExceptionToResult() => this;

        public IBehaviorRegistrationBuilder AddValidation() => this;
    }
}
