using D20Tek.Vertically.Generators.Tests.Parity;
using D20Tek.Vertically.Generators.Tests.Parity.Widgets;

namespace D20Tek.Vertically.Generators.Tests;

/// <summary>
/// Runs the generated <c>[RegisterBehavior]</c> methods in the <c>Parity</c> folder, built by the real
/// compiler, against the slices in the same folder.
/// </summary>
[TestClass]
public sealed class GeneratedBehaviorParityTests
{
    [TestMethod]
    public async Task GeneratedBehaviors_RunForCommands_AndCommandOnlyBehaviorSkipsQueries()
    {
        // Arrange
        var log = new ParityBehaviorLog();
        var services = new ServiceCollection();
        services.AddSingleton(log);
        services.AddVertically(b =>
        {
            b.Behaviors.AddParityTrace().AddParityCommandAudit();
            b.AddParitySlices();
        });
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        await using var scope = provider.CreateAsyncScope();

        // Act
        await scope.ServiceProvider
            .GetRequiredService<ICommandHandler<ArchiveWidget.Command, bool>>()
            .HandleAsync(new ArchiveWidget.Command(Guid.NewGuid()));
        await scope.ServiceProvider
            .GetRequiredService<IQueryHandler<CountWidgets.Query, int>>()
            .HandleAsync(new CountWidgets.Query(null));

        // Assert
        Assert.AreSequenceEqual(["trace:Command", "audit:Command", "trace:Query"], log.Entries);
    }

    [TestMethod]
    public void GeneratedBehavior_CoversEveryScannedHandler()
    {
        // Arrange - Act: a handler with no generated form would throw while building.
        var scanned = Registrations.Build(b =>
        {
            b.Behaviors.AddParityTrace().AddParityCommandAudit();
            Registrations.Scan(b, typeof(ParitySlices).Assembly);
        });

        // Assert
        Assert.IsNotEmpty(scanned.Handlers);
    }
}
