namespace D20Tek.Vertically.Generators.Tests;

/// <summary>
/// The generator writes code only for a project that opts in, with a <c>[RegisterSlices]</c> method,
/// a <c>[RegisterBehavior]</c> method, or a partial feature with no <c>Register</c>. A project without
/// any of these gets nothing, however many slices it declares (v1 release plan, item 1).
/// </summary>
[TestClass]
public sealed class GeneratorOptInTests
{
    // Slices, behaviors and reflection-based registration, with no opt-in signal among them.
    private static readonly string[] NotOptedIn =
    [
        Sources.MixedSlices,
        $$"""
        namespace App
        {
            using Microsoft.Extensions.DependencyInjection;

            {{Sources.Behavior("Retry")}}

            public sealed partial class PartialHandler : ICommandHandler<Ping, int>
            {
                public Task<Result<int>> HandleAsync(Ping command, CancellationToken cancellationToken = default) =>
                    Task.FromResult(Result<int>.Success(1));
            }

            public sealed record Ping : ICommand<int>;

            public sealed partial class HandWritten : IFeature
            {
                public void Register(IVerticallyBuilder builder) { }
            }

            public static class Host
            {
                public static void Configure(IServiceCollection services) =>
                    services.AddVertically(v =>
                    {
                        v.Handlers.RegisterFromAssembly(typeof(Host).Assembly);
                        v.Behaviors.Add(typeof(Retry<,>));
                    });
            }
        }
        """,
    ];

    [TestMethod]
    [ExcludeFromCodeCoverage]
    public void NoOptInSignal_EmitsNothing()
    {
        // Act
        var output = GeneratorHarness.Run(NotOptedIn);

        // Assert
        Assert.IsEmpty(output.Files);
        var errors = output.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.ToString()).ToArray();
        Assert.IsEmpty(errors, string.Join(Environment.NewLine, errors));
    }

    [TestMethod]
    [DataRow(Sources.AppSlices, "App.AppSlices.AddAppSlices.g.cs", DisplayName = "[RegisterSlices] method")]
    [DataRow(Sources.PartialFeature, "App.Archive.ArchiveIssue.Register.g.cs", DisplayName = "partial feature without Register")]
    public void OneOptInSignal_EmitsOnlyItsOwnOutput(string signal, string expectedFile)
    {
        // Act
        var output = GeneratorHarness.Run([.. NotOptedIn, signal]);

        // Assert
        CollectionAssert.AreEquivalent(new[] { expectedFile }, output.Files.Keys.ToArray());
        GeneratorHarness.AssertGeneratedCodeCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void RegisterBehaviorSignal_EmitsOnlyItsOwnOutput()
    {
        // Arrange - a behavior method for the Retry behavior the project already declares.
        const string signal =
            """
            namespace App
            {
                public static partial class AppBehaviors
                {
                    [RegisterBehavior(typeof(Retry<,>))]
                    public static partial IBehaviorRegistrationBuilder AddRetry(this IBehaviorRegistrationBuilder behaviors);
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run([.. NotOptedIn, signal]);

        // Assert
        CollectionAssert.AreEquivalent(new[] { "App.AppBehaviors.AddRetry.g.cs" }, output.Files.Keys.ToArray());
        Assert.Contains("global::App.Ping, int>()", output.Single());
        GeneratorHarness.AssertGeneratedCodeCompilesCleanly(output.Compilation);
    }
}
