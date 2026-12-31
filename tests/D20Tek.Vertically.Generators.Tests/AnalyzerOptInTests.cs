namespace D20Tek.Vertically.Generators.Tests;

/// <summary>
/// The analyzer reports nothing for a project that hasn't opted in to generated registration, except
/// VERT010, which points such a project at it. Any one signal turns every rule on (v1 release plan, item 1).
/// </summary>
[TestClass]
public sealed class AnalyzerOptInTests
{
    // Breaks VERT001, 004, 005 and 006, the rules that don't need a generated method to fire.
    private const string RuleBreakers =
        """
        namespace App
        {
            public sealed record Ping : ICommand<int>;

            public sealed class FirstHandler : ICommandHandler<Ping, int>
            {
                public Task<Result<int>> HandleAsync(Ping command, CancellationToken cancellationToken = default) =>
                    throw new NotSupportedException();
            }

            public sealed class SecondHandler : ICommandHandler<Ping, int>
            {
                public Task<Result<int>> HandleAsync(Ping command, CancellationToken cancellationToken = default) =>
                    throw new NotSupportedException();
            }

            public sealed class NoConstructor : IFeature
            {
                private NoConstructor() { }

                public void Register(IVerticallyBuilder builder) { }
            }

            public sealed class Close : IFeature
            {
                public void Register(IVerticallyBuilder builder) =>
                    builder.Handlers.AddCommandHandler<Handler, Command, int>();

                public sealed record Command(int Id) : ICommand<int>;

                public sealed class Validator : IValidator<Command>
                {
                    public ValidationErrors Validate(Command input) => ValidationErrors.Create();
                }

                public sealed class Handler : ICommandHandler<Command, int>
                {
                    public Task<Result<int>> HandleAsync(Command command, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();
                }
            }

            public sealed record Orphan : ICommand<int>;
        }
        """;

    private static readonly string[] RuleIds = ["VERT001", "VERT004", "VERT005", "VERT006"];

    [TestMethod]
    public async Task NotOptedIn_ReportsNothing()
    {
        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(RuleBreakers, optIn: false);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    public async Task NotOptedIn_StillReportsVERT010()
    {
        // Arrange
        var source =
            $$"""
            {{RuleBreakers}}
            namespace App
            {
                using Microsoft.Extensions.DependencyInjection;

                {{Sources.Behavior("Retry")}}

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
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source, optIn: false);

        // Assert
        Assert.AreSequenceEqual(
            [
                "VERT010: RegisterFromAssembly uses reflection; a [RegisterSlices] method does the same with generated code that is trim- and AOT-safe",
                "VERT010: Add(Type) uses reflection; a [RegisterBehavior] method does the same with generated code that is trim- and AOT-safe",
            ],
            diagnostics);
    }

    [TestMethod]
    [DataRow(Sources.AppSlices, DisplayName = "[RegisterSlices] method")]
    [DataRow(
        """
        namespace App
        {
            public sealed class Retry<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
                where TRequest : notnull where TResult : notnull
            {
                public Task<Result<TResult>> HandleAsync(
                    TRequest request, RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken = default) => next();
            }

            public static partial class AppBehaviors
            {
                [RegisterBehavior(typeof(Retry<,>))]
                public static partial IBehaviorRegistrationBuilder AddRetry(this IBehaviorRegistrationBuilder behaviors);
            }
        }
        """,
        DisplayName = "[RegisterBehavior] method")]
    [DataRow(Sources.OptInSignal, DisplayName = "partial feature without Register")]
    [DataRow(
        "public static class Outer { public sealed partial class Signal : IFeature { } }",
        DisplayName = "partial feature in a non-partial container")]
    [DataRow(
        "public static partial class Bad { [RegisterSlices] public static partial void AddBad(this IVerticallyBuilder builder); }",
        DisplayName = "[RegisterSlices] method with the wrong shape")]
    public async Task OneSignal_TurnsEveryRuleOn(string signal)
    {
        // Act - some signals don't compile on their own (VERT007 and VERT012 explain why).
        var diagnostics = await GeneratorHarness.AnalyzeAsync(RuleBreakers + "\n" + signal, allowCompilerErrors: true, optIn: false);

        // Assert
        var ids = diagnostics.Select(static d => d[..d.IndexOf(':', StringComparison.Ordinal)]).ToHashSet();
        foreach (var id in RuleIds)
        {
            Assert.Contains(id, ids);
        }
    }
}
