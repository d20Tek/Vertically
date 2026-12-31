namespace D20Tek.Vertically.Generators.Tests;

/// <summary>Analyzer diagnostics for <c>[RegisterBehavior]</c> methods and reflection-based registration.</summary>
[TestClass]
public sealed class BehaviorAnalyzerTests
{
    private static readonly string RetryMethod =
        $$"""
        namespace App
        {
            {{Sources.Behavior("Retry")}}

            public static partial class AppBehaviors
            {
                [RegisterBehavior(typeof(Retry<,>))]
                public static partial IBehaviorRegistrationBuilder AddRetry(this IBehaviorRegistrationBuilder behaviors);
            }
        }
        """;

    private static readonly string HiddenRequests =
        $$"""
        namespace App
        {
            public static class Hidden
            {
                public sealed record Ping : ICommand<int>;

                // The map names only the request and result, so a private handler is fine.
                {{Sources.CommandHandler("PrivateHandler", "Ping", "int", "private sealed")}}

                private sealed record Secret : ICommand<int>;

                internal sealed class SecretHandler : ICommandHandler<Secret, int>
                {
                    Task<Result<int>> ICommandHandler<Secret, int>.HandleAsync(Secret command, CancellationToken cancellationToken) =>
                        throw new NotSupportedException();
                }
            }

            public sealed partial class Close : IFeature
            {
                private sealed record Command : ICommand<int>;

                {{Sources.CommandHandler("Handler", "Command", "int", "private sealed")}}
            }
        }
        """;

    [TestMethod]
    public async Task VERT002_RequestTheBehaviorMapCantName_IsReported()
    {
        // Arrange
        var source = RetryMethod + HiddenRequests;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.AreSequenceEqual(
            [
                "VERT002: Generated code can't reference 'SecretHandler' because it, or a type its contract names, is private or file-local; make them internal or public, or mark 'SecretHandler' [ExcludeFromRegistration]",
                "VERT002: Generated code can't reference 'Handler' because it, or a type its contract names, is private or file-local; make them internal or public, or mark 'Handler' [ExcludeFromRegistration]",
            ],
            diagnostics);
    }

    [TestMethod]
    public async Task VERT002_PrivateRequestWithoutABehaviorMethod_IsNotReported()
    {
        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(HiddenRequests);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    public async Task VERT011_ObsoleteRequestTheBehaviorMapLeavesOut_IsReportedOnce()
    {
        // Arrange - the nested handler is also reported for the generated Register, but only once.
        var source =
            $$"""
            {{RetryMethod}}
            namespace App
            {
                [Obsolete("Old.")]
                public sealed record OldCommand : ICommand<int>;

                {{Sources.CommandHandler("OldHandler", "OldCommand", "int")}}

                public sealed partial class Close : IFeature
                {
                    [Obsolete("Old.")]
                    public sealed record Command : ICommand<int>;

                    {{Sources.CommandHandler("Handler", "Command", "int", "private sealed")}}
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.AreSequenceEqual(
            [
                "VERT011: 'OldHandler', or a type its contract names, is obsolete, so generated registration leaves it out; register it by hand or mark it [ExcludeFromRegistration]",
                "VERT011: 'Handler', or a type its contract names, is obsolete, so generated registration leaves it out; register it by hand or mark it [ExcludeFromRegistration]",
            ],
            diagnostics);
    }

    [TestMethod]
    [DataRow(
        "[RegisterBehavior(typeof(Retry<,>))] public static IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b) => b;",
        "it must be a partial method with no body",
        DisplayName = "not partial")]
    [DataRow(
        "[RegisterBehavior(typeof(Retry<,>))] public partial IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b);",
        "it must be static",
        DisplayName = "instance method")]
    [DataRow(
        "[RegisterBehavior(typeof(Retry<,>))] public static partial IVerticallyBuilder Add(IVerticallyBuilder b);",
        "it must take a single IBehaviorRegistrationBuilder parameter",
        DisplayName = "wrong builder")]
    [DataRow(
        "[RegisterBehavior(typeof(Retry<,>))] static partial void Add(IBehaviorRegistrationBuilder b);",
        "it must return IBehaviorRegistrationBuilder",
        DisplayName = "void return")]
    [DataRow(
        "[RegisterBehavior(typeof(Retry<Ping, int>))] public static partial IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b);",
        "its behavior type must be an open generic type, such as typeof(RetryBehavior<,>)",
        DisplayName = "closed behavior")]
    [DataRow(
        "[RegisterBehavior(null!)] public static partial IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b);",
        "its behavior type must be an open generic type, such as typeof(RetryBehavior<,>)",
        DisplayName = "null behavior")]
    [DataRow(
        "[RegisterBehavior(typeof(ValueBehavior<,>))] public static partial IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b);",
        "'ValueBehavior<,>' must be a non-abstract class",
        DisplayName = "struct behavior")]
    [DataRow(
        "[RegisterBehavior(typeof(BaseBehavior<,>))] public static partial IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b);",
        "'BaseBehavior<,>' must be a non-abstract class",
        DisplayName = "abstract behavior")]
    [DataRow(
        "[RegisterBehavior(typeof(OneArgument<>))] public static partial IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b);",
        "'OneArgument<>' must have two type parameters and no generic containing type",
        DisplayName = "one type parameter")]
    [DataRow(
        "[RegisterBehavior(typeof(Outer<>.Inner<,>))] public static partial IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b);",
        "'Outer<>.Inner<,>' must have two type parameters and no generic containing type",
        DisplayName = "generic container")]
    [DataRow(
        "[RegisterBehavior(typeof(NotBehavior<,>))] public static partial IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b);",
        "'NotBehavior<,>' must implement IPipelineBehavior<TRequest, TResult> with its own two type parameters, in that order",
        DisplayName = "not a behavior")]
    [DataRow(
        "[RegisterBehavior(typeof(Swapped<,>))] public static partial IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b);",
        "'Swapped<,>' must implement IPipelineBehavior<TRequest, TResult> with its own two type parameters, in that order",
        DisplayName = "swapped type parameters")]
    [DataRow(
        "[RegisterBehavior(typeof(FixedResult<,>))] public static partial IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b);",
        "'FixedResult<,>' must implement IPipelineBehavior<TRequest, TResult> with its own two type parameters, in that order",
        DisplayName = "fixed result type")]
    public async Task VERT007_WrongShapeOrBehaviorType_IsReported(string method, string problem)
    {
        // Arrange
        var source =
            $$"""
            public sealed record Ping : ICommand<int>;
            {{Sources.CommandHandler("PingHandler", "Ping", "int")}}

            {{Sources.Behavior("Retry")}}
            {{Sources.Behavior("OneArgumentBase")}}

            public struct ValueBehavior<TRequest, TResult>;

            public abstract class BaseBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
                where TRequest : notnull
                where TResult : notnull
            {
                public abstract Task<Result<TResult>> HandleAsync(
                    TRequest request, RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken = default);
            }

            public sealed class OneArgument<TRequest> : OneArgumentBase<TRequest, int>
                where TRequest : notnull;

            public static class Outer<T>
            {
                {{Sources.Behavior("Inner")}}
            }

            public sealed class NotBehavior<TRequest, TResult> : IDisposable
            {
                public void Dispose() { }
            }

            public sealed class Swapped<TResult, TRequest> : OneArgumentBase<TRequest, TResult>
                where TRequest : notnull
                where TResult : notnull;

            public sealed class FixedResult<TRequest, TResult> : OneArgumentBase<TRequest, string>
                where TRequest : notnull;

            public static partial class Behaviors { {{method}} }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source, allowCompilerErrors: true);

        // Assert
        Assert.AreSequenceEqual([$"VERT007: [RegisterBehavior] method 'Add' can't be generated: {problem}"], diagnostics);
    }

    [TestMethod]
    public async Task VERT007_BehaviorMethodImplementedByTheGenerator_IsNotReported()
    {
        // Arrange
        var source =
            $$"""
            {{RetryMethod}}
            namespace App
            {
                public sealed record Ping : ICommand<int>;
                {{Sources.CommandHandler("PingHandler", "Ping", "int")}}
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    [DataRow("b.Handlers.RegisterFromAssembly(typeof(Ping).Assembly);", "RegisterFromAssembly", "[RegisterSlices]", DisplayName = "scan this project")]
    [DataRow(
        "b.Handlers.RegisterFromAssemblies(typeof(object).Assembly, typeof(Ping).Assembly);",
        "RegisterFromAssemblies",
        "[RegisterSlices]",
        DisplayName = "scan several, including this project")]
    [DataRow("b.Behaviors.Add(typeof(Retry<,>));", "Add(Type)", "[RegisterBehavior]", DisplayName = "open generic behavior")]
    public async Task VERT010_ReflectionWithAGeneratedAlternative_IsReported(string call, string method, string replacement)
    {
        // Arrange
        var source = ReflectionSource(call);

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.AreSequenceEqual(
            [$"VERT010: {method} uses reflection; a {replacement} method does the same with generated code that is trim- and AOT-safe"],
            diagnostics);
    }

    [TestMethod]
    [DataRow("b.Handlers.RegisterFromAssembly(typeof(object).Assembly);", DisplayName = "scan another assembly")]
    [DataRow("b.Handlers.RegisterFromAssembly(assembly);", DisplayName = "scan an assembly it can't see")]
    [DataRow("b.Handlers.RegisterFromAssembly(typeof(Ping).Module.Assembly);", DisplayName = "scan through another property")]
    [DataRow("b.Behaviors.Add(typeof(D20Tek.Vertically.Behaviors.LoggingBehavior<,>));", DisplayName = "built-in behavior")]
    [DataRow("b.Behaviors.Add(typeof(NotBehavior<,>));", DisplayName = "type the generator can't close")]
    [DataRow("b.Behaviors.Add(typeof(int[]));", DisplayName = "type with no assembly")]
    [DataRow("b.Behaviors.Add(type);", DisplayName = "behavior type it can't see")]
    [DataRow("b.Behaviors.Add<Retry<Ping, int>>();", DisplayName = "typed behavior")]
    [DataRow("b.ForCommand<Ping>().Add(typeof(Retry<,>));", DisplayName = "per-handler behavior")]
    [DataRow("new List<Type>().Add(typeof(Retry<,>));", DisplayName = "unrelated Add")]
    [DataRow("RegisterFromAssembly(typeof(Ping).Assembly);", DisplayName = "unrelated RegisterFromAssembly")]
    public async Task VERT010_NoGeneratedAlternative_IsNotReported(string call)
    {
        // Arrange
        var source = ReflectionSource(call);

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    private static string ReflectionSource(string call) =>
        $$"""
        namespace App
        {
            public sealed record Ping : ICommand<int>;
            {{Sources.CommandHandler("PingHandler", "Ping", "int")}}

            {{Sources.Behavior("Retry")}}

            public sealed class NotBehavior<TRequest, TResult>;

            public static class Startup
            {
                public static void Configure(IVerticallyBuilder b, System.Reflection.Assembly assembly, Type type)
                {
                    {{call}}
                }

                private static void RegisterFromAssembly(System.Reflection.Assembly assembly) { }
            }
        }
        """;
}
