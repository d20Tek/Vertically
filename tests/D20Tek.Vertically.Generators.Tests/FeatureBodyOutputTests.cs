namespace D20Tek.Vertically.Generators.Tests;

[TestClass]
public sealed class FeatureBodyOutputTests
{
    [TestMethod]
    public void PartialFeature_RegistersNestedHandlersAndValidators_AtAnyDepth()
    {
        // Arrange
        var source =
            $$"""
            namespace App.Issues
            {
                public static partial class Slices
                {
                    public sealed partial class CloseIssue : IFeature
                    {
                        public sealed record Command(int Id) : ICommand<int>;
                        public sealed record Reopen(int Id) : ICommand<int>;
                        public sealed record Count : IQuery<int>;

                        private sealed class Validator : IValidator<Command>
                        {
                            public ValidationErrors Validate(Command input) => ValidationErrors.Create();
                        }

                        {{Sources.CommandHandler("Handler", "Command", "int", "private sealed")}}

                        internal static class Extras
                        {
                            {{Sources.CommandHandler("ReopenHandler", "Reopen", "int")}}

                            internal static class Deeper
                            {
                                {{Sources.QueryHandler("CountHandler", "Count", "int", "public sealed")}}
                            }
                        }

                        // A nested concrete feature registers its own types.
                        public sealed class Audit : IFeature
                        {
                            public void Register(IVerticallyBuilder builder) { }

                            {{Sources.CommandHandler("AuditHandler", "Command", "int")}}
                        }

                        // An abstract nested feature is not run, so its types belong to the outer feature.
                        public abstract class Base : IFeature
                        {
                            public abstract void Register(IVerticallyBuilder builder);

                            public sealed record Ping : ICommand<int>;

                            {{Sources.CommandHandler("PingHandler", "Ping", "int")}}
                        }
                    }
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        GeneratorHarness.VerifySnapshot(
            output.Files["App.Issues.Slices.CloseIssue.Register.g.cs"],
            "PartialFeatureRegister");
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void PartialFeature_SkipsTypesItCantReference()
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

                    // Private inside a private container: the feature can't see it.
                    private static class Hidden
                    {
                        {{Sources.CommandHandler("HiddenHandler", "Command", "int", "private sealed")}}
                    }

                    // Generic container: can't be named without a type argument.
                    public static class Generic<T>
                    {
                        {{Sources.CommandHandler("GenericHandler", "Command", "int")}}
                    }

                    [ExcludeFromRegistration]
                    {{Sources.CommandHandler("ExcludedHandler", "Command", "int")}}

                    [ExcludeFromRegistration]
                    public static class ExcludedContainer
                    {
                        {{Sources.CommandHandler("Handler", "Command", "int")}}
                    }

                    [Obsolete("Removed.")]
                    {{Sources.CommandHandler("ObsoleteHandler", "Command", "int")}}

                    {{Sources.CommandHandler("FileLocalRequestHandler", "FileLocalCommand", "int")}}

                    {{Sources.CommandHandler("UnresolvedRequestHandler", "Missing", "int")}}

                    [Obsolete("Removed.")]
                    public sealed class OldResult;

                    public sealed record ListOld : IQuery<List<OldResult>>;

                    {{Sources.QueryHandler("ObsoleteTypeArgumentHandler", "ListOld", "List<OldResult>")}}

                    public sealed record Names : IQuery<string[]>;

                    {{Sources.QueryHandler("ArrayResultHandler", "Names", "string[]")}}

                    public abstract class AbstractHandler : ICommandHandler<Command, int>
                    {
                        public Task<Result<int>> HandleAsync(Command command, CancellationToken cancellationToken = default) =>
                            throw new NotSupportedException();
                    }

                    public sealed class NotASlice;

                    public interface INested
                    {
                        public sealed class InInterface : IValidator<Command>
                        {
                            public ValidationErrors Validate(Command input) => ValidationErrors.Create();
                        }
                    }
                }

                file sealed record FileLocalCommand(int Id) : ICommand<int>;
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        var lines = RegistrationLines(output.Files["App.Close.Register.g.cs"]);
        Assert.AreSequenceEqual(
            [
                "builder.Handlers.AddQueryHandler<global::App.Close.ArrayResultHandler, global::App.Close.Names, string[]>();",
                "builder.Handlers.AddCommandHandler<global::App.Close.Handler, global::App.Close.Command, int>();",
                "builder.Handlers.AddValidator<global::App.Close.INested.InInterface>();",
            ],
            lines);
        GeneratorHarness.AssertGeneratedCodeCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void ObsoleteFeature_RegistersObsoleteNestedTypes_WithoutWarnings()
    {
        // Arrange
        var source =
            $$"""
            namespace App
            {
                [Obsolete("Use Close2.")]
                public sealed partial class Close : IFeature
                {
                    public sealed record Command(int Id) : ICommand<int>;

                    [Obsolete("Removed.")]
                    {{Sources.CommandHandler("Handler", "Command", "int", "private sealed")}}
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        Assert.AreSequenceEqual(
            ["builder.Handlers.AddCommandHandler<global::App.Close.Handler, global::App.Close.Command, int>();"],
            RegistrationLines(output.Files["App.Close.Register.g.cs"]));
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void GenericRecordFeatureInGlobalNamespace_ReproducesTypeParameters()
    {
        // Arrange
        var source =
            $$"""
            public sealed partial record Lookup<TKey> : IFeature
                where TKey : notnull
            {
                public sealed record Query(TKey Key) : IQuery<TKey>;

                {{Sources.QueryHandler("Handler", "Query", "TKey")}}
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        GeneratorHarness.VerifySnapshot(output.Files["Lookup_1.Register.g.cs"], "GenericFeatureRegister");
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void EmptyPartialFeature_EmitsEmptyRegister()
    {
        // Arrange
        const string source = "public sealed partial class Empty : IFeature;";

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        Assert.IsEmpty(RegistrationLines(output.Single()));
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void FeatureDeclaredInSeveralParts_EmitsOneRegister()
    {
        // Arrange
        var source =
            $$"""
            namespace App
            {
                public sealed partial class Close;

                public sealed partial class Close : IFeature
                {
                    public sealed record Command(int Id) : ICommand<int>;
                }

                public sealed partial class Close : global::D20Tek.Vertically.IFeature
                {
                    {{Sources.CommandHandler("Handler", "Command", "int")}}
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        Assert.AreEqual("App.Close.Register.g.cs", output.Files.Keys.Single());
        Assert.HasCount(1, RegistrationLines(output.Single()));
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    [DataRow(
        "public sealed partial class F : IFeature { public void Register(IVerticallyBuilder builder) { } }",
        DisplayName = "hand-written Register")]
    [DataRow(
        "public sealed partial class F : IFeature { void IFeature.Register(IVerticallyBuilder builder) { } }",
        DisplayName = "explicit Register")]
    [DataRow(
        "public sealed partial class F : IFeature { [System.Diagnostics.DebuggerStepThrough, System.CodeDom.Compiler.GeneratedCode(\"OtherTool\", \"1.0\")] public void Register(IVerticallyBuilder builder) { } }",
        DisplayName = "Register generated by another tool")]
    [DataRow(
        "public sealed partial class F : IFeature { [System.CodeDom.Compiler.GeneratedCode(null, null)] public void Register(IVerticallyBuilder builder) { } }",
        DisplayName = "Register generated by an unnamed tool")]
    [DataRow(
        "public class Base : IFeature { public void Register(IVerticallyBuilder builder) { } }\n" +
        "public sealed partial class F : Base, IFeature;",
        DisplayName = "inherited Register")]
    [DataRow(
        "namespace Other { public interface IFeature; }\n" +
        "public sealed partial class F : Other.IFeature;",
        DisplayName = "lookalike IFeature")]
    [DataRow(
        "public sealed class F : IFeature { public void Register(IVerticallyBuilder builder) { } }",
        DisplayName = "not partial")]
    [DataRow(
        "public static class Outer { public sealed partial class F : IFeature { } }",
        DisplayName = "container not partial")]
    [DataRow(
        "public sealed partial class F : ICommandHandler<Ping, int> " +
        "{ public Task<Result<int>> HandleAsync(Ping c, CancellationToken t = default) => throw new NotSupportedException(); }\n" +
        "public sealed record Ping : ICommand<int>;",
        DisplayName = "partial handler, not a feature")]
    public void NoGeneratedRegister(string source)
    {
        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        Assert.IsEmpty(output.Files);
    }

    private static string[] RegistrationLines(string text) =>
        [.. text.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("builder.Handlers.", StringComparison.Ordinal))];
}
