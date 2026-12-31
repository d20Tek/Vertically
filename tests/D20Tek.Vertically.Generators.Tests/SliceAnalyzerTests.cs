namespace D20Tek.Vertically.Generators.Tests;

[TestClass]
public sealed class SliceAnalyzerTests
{
    private const string Ping =
        """
        namespace App
        {
            public sealed record Ping : ICommand<int>;
        }
        """;

    [TestMethod]
    public async Task VERT001_SecondHandlerForTheSameRequest_IsReported()
    {
        // Arrange
        var source =
            $$"""
            {{Ping}}
            namespace App
            {
                {{Sources.CommandHandler("FirstHandler", "Ping", "int")}}
                {{Sources.CommandHandler("SecondHandler", "Ping", "int")}}
                {{Sources.CommandHandler("ThirdHandler", "Ping", "int")}}
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.AreSequenceEqual(
            [
                "VERT001: 'D20Tek.Vertically.ICommandHandler<App.Ping, int>' is implemented by both 'App.FirstHandler' and 'App.SecondHandler', so registration fails at startup; remove one or mark it [ExcludeFromRegistration]",
                "VERT001: 'D20Tek.Vertically.ICommandHandler<App.Ping, int>' is implemented by both 'App.FirstHandler' and 'App.ThirdHandler', so registration fails at startup; remove one or mark it [ExcludeFromRegistration]",
            ],
            diagnostics);
    }

    [TestMethod]
    public async Task VERT001_ExcludedOrAbstractSecondHandler_IsNotReported()
    {
        // Arrange
        var source =
            $$"""
            {{Ping}}
            namespace App
            {
                {{Sources.CommandHandler("Handler", "Ping", "int")}}

                [ExcludeFromRegistration]
                {{Sources.CommandHandler("Alternative", "Ping", "int")}}

                {{Sources.CommandHandler("HandlerBase", "Ping", "int", "public abstract")}}
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    public async Task VERT002_TooPrivateLooseTypes_AreReported()
    {
        // Arrange
        var source =
            $$"""
            {{Sources.AppSlices}}
            namespace App
            {
                public static class Hidden
                {
                    public sealed record Ping : ICommand<int>;
                    {{Sources.CommandHandler("PrivateHandler", "Ping", "int", "private sealed")}}

                    private sealed record Secret : ICommand<int>;
                    internal sealed class SecretHandler : ICommandHandler<Secret, int>
                    {
                        Task<Result<int>> ICommandHandler<Secret, int>.HandleAsync(Secret command, CancellationToken cancellationToken) =>
                            throw new NotSupportedException();
                    }
                }

                file sealed record FileCommand : ICommand<int>;
                {{Sources.CommandHandler("FileHandler", "FileCommand", "int", "file sealed")}}
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.AreSequenceEqual(
            [
                "VERT002: Generated code can't reference 'PrivateHandler' because it, or a type its contract names, is private or file-local; make them internal or public, or mark 'PrivateHandler' [ExcludeFromRegistration]",
                "VERT002: Generated code can't reference 'SecretHandler' because it, or a type its contract names, is private or file-local; make them internal or public, or mark 'SecretHandler' [ExcludeFromRegistration]",
                "VERT002: Generated code can't reference 'FileHandler' because it, or a type its contract names, is private or file-local; make them internal or public, or mark 'FileHandler' [ExcludeFromRegistration]",
            ],
            diagnostics);
    }

    [TestMethod]
    [DataRow("", DisplayName = "no [RegisterSlices] method")]
    [DataRow(
        """
        namespace App.Covered
        {
            public static partial class CoveredSlices
            {
                [RegisterSlices(Namespace = "App.Covered")]
                public static partial IVerticallyBuilder AddCoveredSlices(this IVerticallyBuilder builder);
            }

            public sealed record Pong : ICommand<int>;

            public sealed class PongHandler : ICommandHandler<Pong, int>
            {
                public Task<Result<int>> HandleAsync(Pong command, CancellationToken cancellationToken = default) =>
                    throw new NotSupportedException();
            }
        }
        """,
        DisplayName = "outside the method's namespace")]
    public async Task VERT002_PrivateTypeNoMethodCovers_IsNotReported(string slicesMethod)
    {
        // Arrange
        var source =
            $$"""
            {{slicesMethod}}
            namespace App.Other
            {
                public static class Hidden
                {
                    public sealed record Ping : ICommand<int>;
                    {{Sources.CommandHandler("PrivateHandler", "Ping", "int", "private sealed")}}
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    public async Task VERT003_InheritedContracts_AreReported()
    {
        // Arrange
        var source =
            $$"""
            {{Sources.AppSlices}}
            {{Ping}}
            namespace App
            {
                {{Sources.CommandHandler("HandlerBase", "Ping", "int", "public abstract")}}
                public sealed class Special : HandlerBase;

                public abstract class FeatureBase : IFeature
                {
                    public void Register(IVerticallyBuilder builder) { }
                }

                public sealed class Derived : FeatureBase;

                public abstract class ValidatorBase : IValidator<Ping>
                {
                    public ValidationErrors Validate(Ping input) => ValidationErrors.Create();
                }

                public sealed class SpecialValidator : ValidatorBase;

                public abstract class AsyncValidatorBase : IAsyncValidator<Ping>
                {
                    public Task<ValidationErrors> ValidateAsync(Ping input, CancellationToken cancellationToken = default) =>
                        Task.FromResult(ValidationErrors.Create());
                }

                public sealed class SpecialAsyncValidator : AsyncValidatorBase;
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.AreSequenceEqual(
            [
                "VERT003: 'Special' only inherits 'ICommandHandler<Ping, int>', so [RegisterSlices] doesn't find it; name the interface in its own base list",
                "VERT003: 'Derived' only inherits 'IFeature', so [RegisterSlices] doesn't find it; name the interface in its own base list",
                "VERT003: 'SpecialValidator' only inherits 'IValidator<Ping>', so [RegisterSlices] doesn't find it; name the interface in its own base list",
                "VERT003: 'SpecialAsyncValidator' only inherits 'IAsyncValidator<Ping>', so [RegisterSlices] doesn't find it; name the interface in its own base list",
            ],
            diagnostics);
    }

    [TestMethod]
    public async Task VERT003_ContractsRepeatedInTheBaseList_AreNotReported()
    {
        // Arrange
        var source =
            $$"""
            {{Sources.AppSlices}}
            {{Ping}}
            namespace App
            {
                {{Sources.CommandHandler("HandlerBase", "Ping", "int", "public abstract")}}
                public sealed class Special : HandlerBase, ICommandHandler<Ping, int>;

                public abstract class FeatureBase : IFeature
                {
                    public void Register(IVerticallyBuilder builder) { }
                }

                public sealed class Derived : FeatureBase, IFeature
                {
                    // Owned by the feature, so the generator doesn't need to find it.
                    public sealed class NestedValidator : ValidatorBase;
                }

                public abstract class ValidatorBase : IValidator<Ping>
                {
                    public ValidationErrors Validate(Ping input) => ValidationErrors.Create();
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    public async Task VERT004_FeatureWithoutPublicParameterlessConstructor_IsReported()
    {
        // Arrange
        var source =
            $$"""
            {{Sources.AppSlices}}
            namespace App
            {
                public sealed class Configured(string name) : IFeature
                {
                    public void Register(IVerticallyBuilder builder) => _ = name;
                }

                public sealed class Hidden : IFeature
                {
                    private Hidden() { }

                    public void Register(IVerticallyBuilder builder) { }
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.AreSequenceEqual(
            [
                "VERT004: Feature 'Configured' needs a public parameterless constructor, because Vertically creates it to call Register",
                "VERT004: Feature 'Hidden' needs a public parameterless constructor, because Vertically creates it to call Register",
            ],
            diagnostics);
    }

    [TestMethod]
    public async Task VERT004_FeaturesVerticallyNeverCreates_AreNotReported()
    {
        // Arrange
        var source =
            """
            namespace App
            {
                [ExcludeFromRegistration]
                public sealed class Excluded(string name) : IFeature
                {
                    public void Register(IVerticallyBuilder builder) => _ = name;
                }

                public abstract class Base(string name) : IFeature
                {
                    public void Register(IVerticallyBuilder builder) => _ = name;
                }

                public sealed class Generic<T>(T value) : IFeature
                {
                    public void Register(IVerticallyBuilder builder) => _ = value;
                }

                public sealed class Plain : IFeature
                {
                    public void Register(IVerticallyBuilder builder) { }
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    [DataRow(
        "builder.Handlers.AddCommandHandler<Handler, Command, int>();",
        DisplayName = "validator left out")]
    [DataRow(
        "builder.Handlers.AddCommandHandler<Handler, Command, int>(); Trace(__arglist(\"Close\"));",
        DisplayName = "an __arglist argument has no parameter")]
    public async Task VERT005_HandWrittenRegisterMissesANestedType_IsReported(string registerBody)
    {
        // Arrange
        var source =
            $$"""
            namespace App
            {
                public sealed class Close : IFeature
                {
                    // A field initializer is an operation block with no method.
                    private readonly int _calls = 1;

                    public void Register(IVerticallyBuilder builder)
                    {
                        {{registerBody}}
                    }

                    public int Calls() => _calls;

                    private static void Trace(__arglist) { }

                    public sealed record Command(int Id) : ICommand<int>;

                    public sealed class Validator : IValidator<Command>
                    {
                        public ValidationErrors Validate(Command input) => ValidationErrors.Create();
                    }

                    {{Sources.CommandHandler("Handler", "Command", "int")}}
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.AreSequenceEqual(
            ["VERT005: 'Validator' is nested in feature 'Close', but its Register method never registers it"],
            diagnostics);
    }

    [TestMethod]
    public async Task VERT005_GeneratedRegisterCantAccessANestedType_IsReported()
    {
        // Arrange
        var source =
            $$"""
            namespace App
            {
                public sealed partial class Close : IFeature
                {
                    public sealed record Command(int Id) : ICommand<int>;
                    public sealed record Reopen(int Id) : ICommand<int>;

                    {{Sources.CommandHandler("Handler", "Command", "int", "private sealed")}}

                    private static class Hidden
                    {
                        {{Sources.CommandHandler("HiddenHandler", "Reopen", "int", "private sealed")}}
                    }
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.AreSequenceEqual(
            ["VERT005: 'HiddenHandler' is nested in feature 'Close', but the generated Register can't access it"],
            diagnostics);
    }

    [TestMethod]
    [DataRow(
        "public void Register(IVerticallyBuilder builder) => Helpers.Register(builder);",
        DisplayName = "builder handed to a helper")]
    [DataRow(
        "public void Register(IVerticallyBuilder builder) => Helpers.RegisterHandlers(builder.Handlers);",
        DisplayName = "handler builder handed to a helper")]
    [DataRow(
        """
        void IFeature.Register(IVerticallyBuilder builder)
        {
            builder.Handlers.AddCommandHandler<Handler, Command, int>().AddValidator<Validator>();
            _ = VerticallyDiagnostics.PrintRegistrations(builder);
        }
        """,
        DisplayName = "explicit Register that registers everything")]
    public async Task VERT005_RegisterThatMayRegisterEverything_IsNotReported(string register)
    {
        // Arrange
        var source =
            $$"""
            namespace App
            {
                public sealed class Close : IFeature
                {
                    {{register}}

                    public sealed record Command(int Id) : ICommand<int>;

                    public sealed class Validator : IValidator<Command>
                    {
                        public ValidationErrors Validate(Command input) => ValidationErrors.Create();
                    }

                    {{Sources.CommandHandler("Handler", "Command", "int")}}
                }

                public static class Helpers
                {
                    public static void Register(IVerticallyBuilder builder) =>
                        builder.Handlers.AddCommandHandler<Close.Handler, Close.Command, int>().AddValidator<Close.Validator>();

                    public static void RegisterHandlers(IHandlerRegistrationBuilder handlers) =>
                        handlers.AddCommandHandler<Close.Handler, Close.Command, int>().AddValidator<Close.Validator>();
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    public async Task VERT005_RegisterVerticallyNeverRuns_IsNotChecked()
    {
        // Arrange
        var source =
            $$"""
            namespace App
            {
                [ExcludeFromRegistration]
                public sealed class Excluded : IFeature
                {
                    public void Register(IVerticallyBuilder builder) { }

                    public sealed record Command(int Id) : ICommand<int>;
                    {{Sources.CommandHandler("Handler", "Command", "int")}}
                }

                public abstract class Base : IFeature
                {
                    public void Register(IVerticallyBuilder builder) { }

                    public sealed record Command(int Id) : ICommand<int>;
                    {{Sources.CommandHandler("Handler", "Command", "int")}}
                }

                public sealed class NotAFeature
                {
                    public void Register(IVerticallyBuilder builder) { }

                    public sealed record Command(int Id) : ICommand<int>;
                    {{Sources.CommandHandler("Handler", "Command", "int")}}
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    public async Task VERT006_RequestsWithoutHandlers_AreReported()
    {
        // Arrange
        const string source =
            """
            namespace App
            {
                public sealed record Orphan : ICommand<int>;
                public readonly record struct OrphanQuery : IQuery<int>;
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.AreSequenceEqual(
            [
                "VERT006: 'Orphan' has no handler in this project",
                "VERT006: 'OrphanQuery' has no handler in this project",
            ],
            diagnostics);
    }

    [TestMethod]
    public async Task VERT006_HandledAbstractAndInterfaceRequests_AreNotReported()
    {
        // Arrange
        var source =
            $$"""
            {{Ping}}
            namespace App
            {
                {{Sources.CommandHandler("HandlerBase", "Ping", "int", "public abstract")}}

                public abstract record BaseCommand : ICommand<int>;
                public interface ISpecialQuery : IQuery<int>;
                public sealed record Lookup<T> : IQuery<int>;

                {{Sources.QueryHandler("LookupHandler", "Lookup<string>", "int")}}
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    [DataRow(
        "[RegisterSlices] public static IVerticallyBuilder Add(this IVerticallyBuilder builder) => builder;",
        "it must be a partial method with no body",
        DisplayName = "not partial")]
    [DataRow(
        "[RegisterSlices] public static partial IVerticallyBuilder Add(this IVerticallyBuilder builder);\n" +
        "public static partial IVerticallyBuilder Add(this IVerticallyBuilder builder) => builder;",
        "it already has an implementation",
        DisplayName = "already implemented")]
    [DataRow(
        "[RegisterSlices] public partial IVerticallyBuilder Add(IVerticallyBuilder builder);",
        "it must be static",
        DisplayName = "instance method")]
    [DataRow(
        "[RegisterSlices] public static partial IVerticallyBuilder Add<T>(this IVerticallyBuilder builder);",
        "it can't be generic",
        DisplayName = "generic method")]
    [DataRow(
        "[RegisterSlices] public static partial IVerticallyBuilder Add(this IVerticallyBuilder builder, int count);",
        "it must take a single IVerticallyBuilder parameter",
        DisplayName = "two parameters")]
    [DataRow(
        "[RegisterSlices] public static partial IVerticallyBuilder Add(ref IVerticallyBuilder builder);",
        "it must take a single IVerticallyBuilder parameter",
        DisplayName = "ref parameter")]
    [DataRow(
        "[RegisterSlices] public static partial IHandlerRegistrationBuilder Add(this IHandlerRegistrationBuilder handlers);",
        "it must take a single IVerticallyBuilder parameter",
        DisplayName = "handler builder parameter")]
    [DataRow(
        "[RegisterSlices] static partial void Add(IVerticallyBuilder builder);",
        "it must return IVerticallyBuilder",
        DisplayName = "void return")]
    public async Task VERT007_WrongShape_IsReported(string method, string problem)
    {
        // Arrange
        var source = $$"""public static partial class Slices { {{method}} }""";

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source, allowCompilerErrors: true);

        // Assert
        Assert.AreSequenceEqual([$"VERT007: [RegisterSlices] method 'Add' can't be generated: {problem}"], diagnostics);
    }

    [TestMethod]
    [DataRow(
        "public static partial class Slices<T> { [RegisterSlices] public static partial IVerticallyBuilder Add(IVerticallyBuilder builder); }",
        "its containing types can't be generic",
        DisplayName = "generic container")]
    [DataRow(
        "public static class Outer { public static partial class Slices { [RegisterSlices] public static partial IVerticallyBuilder Add(IVerticallyBuilder builder); } }",
        "its containing type 'Outer' must be partial",
        DisplayName = "non-partial container")]
    public async Task VERT007_WrongContainer_IsReported(string source, string problem)
    {
        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source, allowCompilerErrors: true);

        // Assert
        Assert.AreSequenceEqual([$"VERT007: [RegisterSlices] method 'Add' can't be generated: {problem}"], diagnostics);
    }

    [TestMethod]
    public async Task VERT007_ImplementedByTheGenerator_IsNotReported()
    {
        // Arrange
        var source =
            $$"""
            {{Sources.AppSlices}}
            public static partial class Other
            {
                public static IVerticallyBuilder NotGenerated(IVerticallyBuilder builder) => builder;
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    public async Task VERT008_PartialFeatureWithNothingNested_IsReported()
    {
        // Arrange
        const string source = "public sealed partial class Empty : IFeature;";

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.AreSequenceEqual(
            ["VERT008: Feature 'Empty' has no nested handlers or validators, so its generated Register does nothing"],
            diagnostics);
    }

    [TestMethod]
    public async Task VERT008_PartialFeatureWithANestedHandler_OrAHandWrittenRegister_IsNotReported()
    {
        // Arrange
        var source =
            $$"""
            namespace App
            {
                public sealed partial class Close : IFeature
                {
                    public sealed record Command(int Id) : ICommand<int>;
                    {{Sources.CommandHandler("Handler", "Command", "int", "private sealed")}}
                }

                public sealed partial class HandWritten : IFeature
                {
                    public void Register(IVerticallyBuilder builder) { }
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    [DataRow("App.Missing", "VERT009: [RegisterSlices] method 'AddSlices' is limited to namespace 'App.Missing', which has no features, handlers, or validators it can register")]
    [DataRow("App", null)]
    [DataRow("App.Present", null)]
    public async Task VERT009_NamespaceFilter_IsReportedOnlyWhenItMatchesNothing(string filter, string? expected)
    {
        // Arrange
        var source =
            $$"""
            namespace App
            {
                public static partial class Slices
                {
                    [RegisterSlices(Namespace = "{{filter}}")]
                    public static partial IVerticallyBuilder AddSlices(this IVerticallyBuilder builder);
                }
            }

            namespace App.Present
            {
                public sealed record Ping : ICommand<int>;
                {{Sources.CommandHandler("Handler", "Ping", "int")}}
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.AreSequenceEqual(expected is null ? [] : [expected], diagnostics);
    }

    [TestMethod]
    public async Task VERT011_ObsoleteSlicesTheGeneratorSkips_AreReported()
    {
        // Arrange
        var source =
            $$"""
            {{Sources.AppSlices}}
            {{Ping}}
            namespace App
            {
                [Obsolete("Old.")]
                {{Sources.CommandHandler("OldHandler", "Ping", "int")}}

                [Obsolete("Old.")]
                public sealed record OldCommand : ICommand<int>;

                {{Sources.CommandHandler("NewHandler", "OldCommand", "int")}}

                public sealed partial class Close : IFeature
                {
                    public sealed record Command(int Id) : ICommand<int>;

                    [Obsolete("Old.")]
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
                "VERT011: 'NewHandler', or a type its contract names, is obsolete, so generated registration leaves it out; register it by hand or mark it [ExcludeFromRegistration]",
                "VERT011: 'Handler', or a type its contract names, is obsolete, so generated registration leaves it out; register it by hand or mark it [ExcludeFromRegistration]",
            ],
            diagnostics);
    }

    [TestMethod]
    public async Task VERT011_ObsoleteSlicesTheGeneratorRegistersOrNeverSees_AreNotReported()
    {
        // Arrange
        var source =
            $$"""
            {{Ping}}
            namespace App
            {
                // No [RegisterSlices] method, so nothing would register this.
                [Obsolete("Old.")]
                {{Sources.CommandHandler("OldHandler", "Ping", "int")}}

                // Inside an obsolete feature, obsolete types can be registered without warnings.
                [Obsolete("Old.")]
                public sealed partial class Close : IFeature
                {
                    public sealed record Command(int Id) : ICommand<int>;

                    [Obsolete("Old.")]
                    {{Sources.CommandHandler("Handler", "Command", "int", "private sealed")}}
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.IsEmpty(diagnostics);
    }

    [TestMethod]
    public async Task VERT012_PartialFeatureInANonPartialContainer_IsReported()
    {
        // Arrange
        var source =
            $$"""
            public static class Outer
            {
                public sealed partial class Close : IFeature
                {
                    public sealed record Command(int Id) : ICommand<int>;
                    {{Sources.CommandHandler("Handler", "Command", "int", "private sealed")}}
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source, allowCompilerErrors: true);

        // Assert
        Assert.AreSequenceEqual(
            ["VERT012: Register can't be generated for feature 'Close' because its containing type 'Outer' is not partial"],
            diagnostics);
    }

    [TestMethod]
    public async Task VERT012_PartialFeatureInAPartialContainer_IsNotReported()
    {
        // Arrange
        var source =
            $$"""
            public static partial class Outer
            {
                public sealed partial class Close : IFeature
                {
                    public sealed record Command(int Id) : ICommand<int>;
                    {{Sources.CommandHandler("Handler", "Command", "int", "private sealed")}}
                }
            }
            """;

        // Act
        var diagnostics = await GeneratorHarness.AnalyzeAsync(source);

        // Assert
        Assert.IsEmpty(diagnostics);
    }
}
