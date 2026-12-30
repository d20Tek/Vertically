namespace D20Tek.Vertically.Generators.Tests;

[TestClass]
public sealed class RegisterSlicesOutputTests
{
    [TestMethod]
    public void MixedSlices_EmitsFeaturesFirstThenLooseTypes_SortedByName()
    {
        // Arrange - Act
        var output = GeneratorHarness.Run(Sources.AppSlices, Sources.MixedSlices);

        // Assert
        Assert.AreEqual("App.AppSlices.AddAppSlices.g.cs", output.Files.Keys.Single());
        GeneratorHarness.VerifySnapshot(output.Single(), "MixedSlices");
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void NamespaceFilter_LimitsToNamespaceAndBelow()
    {
        // Arrange
        const string methods =
            """
            namespace App
            {
                public static partial class AreaSlices
                {
                    [RegisterSlices(Namespace = "App.Issues")]
                    public static partial IVerticallyBuilder AddIssues(this IVerticallyBuilder builder);

                    [RegisterSlices(Namespace = "App")]
                    public static partial IVerticallyBuilder AddApp(this IVerticallyBuilder builder);

                    [RegisterSlices(Namespace = "App.Iss")]
                    public static partial IVerticallyBuilder AddPartialName(this IVerticallyBuilder builder);
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(methods, Sources.MixedSlices);

        // Assert
        GeneratorHarness.VerifySnapshot(output.Files["App.AreaSlices.AddIssues.g.cs"], "NamespaceFilter");
        var app = output.Files["App.AreaSlices.AddApp.g.cs"];
        Assert.Contains("global::App.Issues.CreateIssue", app);
        Assert.Contains("global::App.Reports.Audit", app);
        Assert.DoesNotContain("GeneratedRegistrations.Run", output.Files["App.AreaSlices.AddPartialName.g.cs"]);
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void SkippedTypes_AreLeftOut_AndOutputStillCompiles()
    {
        // Arrange
        var slices =
            $$"""
            namespace App
            {
                public sealed record Ping(int Id) : ICommand<int>;
                internal sealed record Hidden(int Id) : ICommand<int>;

                {{Sources.CommandHandler("PingHandler", "Ping", "int")}}

                public abstract class HandlerBase : ICommandHandler<Ping, int>
                {
                    public Task<Result<int>> HandleAsync(Ping command, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();
                }

                // Only inherits its contract, so the generator can't find it (VERT003 in step 4).
                public sealed class InheritsOnly : HandlerBase;

                {{Sources.CommandHandler("OpenHandler<T>", "Ping", "int")}}

                public static class Generic<T>
                {
                    {{Sources.CommandHandler("NestedInGeneric", "Ping", "int")}}
                }

                public static class Container
                {
                    {{Sources.CommandHandler("PrivateHandler", "Ping", "int", "private sealed")}}

                    private sealed record Secret(int Id) : ICommand<int>;

                    // The handler is nameable but its request isn't.
                    internal sealed class SecretHandler : ICommandHandler<Secret, int>
                    {
                        Task<Result<int>> ICommandHandler<Secret, int>.HandleAsync(Secret command, CancellationToken cancellationToken) =>
                            throw new NotSupportedException();
                    }

                    // The request is a public generic closed over a private type.
                    internal sealed class WrappedSecretHandler : ICommandHandler<Wrapped<Secret>, int>
                    {
                        Task<Result<int>> ICommandHandler<Wrapped<Secret>, int>.HandleAsync(Wrapped<Secret> command, CancellationToken cancellationToken) =>
                            throw new NotSupportedException();
                    }
                }

                public sealed record Wrapped<T>(T Value) : ICommand<int>;

                public sealed class OnlyParameterizedConstructor(int value) : IFeature
                {
                    public void Register(IVerticallyBuilder builder) => _ = value;
                }

                [ExcludeFromRegistration]
                {{Sources.CommandHandler("ExcludedHandler", "Ping", "int")}}

                [ExcludeFromRegistration]
                public static class ExcludedContainer
                {
                    {{Sources.CommandHandler("Handler", "Ping", "int")}}
                }

                public struct StructHandler : ICommandHandler<Ping, int>
                {
                    public Task<Result<int>> HandleAsync(Ping command, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();
                }

                public sealed class NoPublicConstructor : IFeature
                {
                    private NoPublicConstructor() { }

                    public void Register(IVerticallyBuilder builder) { }
                }

                internal static class Features
                {
                    private sealed class PrivateFeature : IFeature
                    {
                        public void Register(IVerticallyBuilder builder) { }
                    }
                }
            }
            """;
        const string fileLocal =
            """
            namespace App
            {
                file sealed class FileLocalHandler : ICommandHandler<Ping, int>
                {
                    public Task<Result<int>> HandleAsync(Ping command, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(Sources.AppSlices, slices, fileLocal);

        // Assert
        GeneratorHarness.VerifySnapshot(output.Single(), "SkippedTypes");
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void ObsoleteTypes_AreLeftOut_SoGeneratedCodeHasNoObsoleteWarnings()
    {
        // Arrange
        var slices =
            $$"""
            namespace App
            {
                public sealed record Ping(int Id) : ICommand<int>;

                [Obsolete("Use Ping.")]
                public sealed record OldPing(int Id) : ICommand<int>;

                [Obsolete("Use Ping.")]
                public sealed class OldResult;

                public sealed record Modern(int Id) : IQuery<List<OldResult>>;

                {{Sources.CommandHandler("PingHandler", "Ping", "int")}}

                [Obsolete("Removed.")]
                {{Sources.CommandHandler("ObsoleteHandler", "Ping", "int")}}

                [Obsolete("Removed.", error: true)]
                {{Sources.CommandHandler("ObsoleteErrorHandler", "Ping", "int")}}

                {{Sources.CommandHandler("OldRequestHandler", "OldPing", "int")}}
                {{Sources.QueryHandler("OldResultHandler", "Modern", "List<OldResult>")}}

                [Obsolete("Removed.")]
                public sealed class ObsoleteFeature : IFeature
                {
                    public void Register(IVerticallyBuilder builder) { }
                }

                [Obsolete("Removed.")]
                public static class ObsoleteContainer
                {
                    {{Sources.CommandHandler("Handler", "Ping", "int")}}
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(Sources.AppSlices, slices);

        // Assert
        var text = output.Single();
        var registrations = text.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("handlers.", StringComparison.Ordinal));
        Assert.AreSequenceEqual(["handlers.AddCommandHandler<global::App.PingHandler, global::App.Ping, int>();"], registrations.ToArray());
        GeneratorHarness.AssertGeneratedCodeCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void NamedContractPlusInheritedContract_RegistersBoth()
    {
        // Arrange
        var slices =
            $$"""
            namespace App
            {
                public sealed record Ping(int Id) : ICommand<int>;

                public abstract class HandlerBase : ICommandHandler<Ping, int>
                {
                    public Task<Result<int>> HandleAsync(Ping command, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();
                }

                public sealed class Special : HandlerBase, IValidator<Ping>
                {
                    public ValidationErrors Validate(Ping input) => ValidationErrors.Create();
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(Sources.AppSlices, slices);

        // Assert
        var text = output.Single();
        Assert.Contains("handlers.AddCommandHandler<global::App.Special, global::App.Ping, int>();", text);
        Assert.Contains("handlers.AddValidator<global::App.Special>();", text);
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void BaseListSpellings_QualifiedAliasedAndLookalikes_AreHandled()
    {
        // Arrange
        var slices =
            $$"""
            using V = D20Tek.Vertically;

            namespace Other.D20Tek.Vertically
            {
                public interface IFeature;
            }

            namespace Lookalikes
            {
                public interface IValidator<T>;
            }

            namespace App
            {
                public interface IValidator;

                public sealed record Ping(int Id) : ICommand<int>;

                public sealed class Qualified : global::D20Tek.Vertically.ICommandHandler<Ping, int>
                {
                    public Task<Result<int>> HandleAsync(Ping command, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();
                }

                public sealed class Aliased : V::IFeature
                {
                    public void Register(IVerticallyBuilder builder) { }
                }

                public sealed class WithObjectBase : object, IValidator<Ping>
                {
                    public ValidationErrors Validate(Ping input) => ValidationErrors.Create();
                }

                // Same names, other namespaces: not Vertically contracts.
                public sealed class LookalikeFeature : Other.D20Tek.Vertically.IFeature;
                public sealed class LookalikeValidator : IValidator;
                public sealed class LookalikeGenericValidator : Lookalikes.IValidator<Ping>;

                // Other attributes don't affect registration.
                [System.ComponentModel.Description("audited")]
                [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
                public sealed class Attributed : IValidator<Ping>
                {
                    public ValidationErrors Validate(Ping input) => ValidationErrors.Create();
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(Sources.AppSlices, slices);

        // Assert
        var text = output.Single();
        Assert.Contains("handlers.AddFeature<global::App.Aliased>();", text);
        Assert.Contains("handlers.AddCommandHandler<global::App.Qualified, global::App.Ping, int>();", text);
        Assert.Contains("handlers.AddValidator<global::App.WithObjectBase>();", text);
        Assert.Contains("handlers.AddValidator<global::App.Attributed>();", text);
        Assert.DoesNotContain("Lookalike", text);
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void UnresolvedTypeArgument_IsLeftOut()
    {
        // Arrange - the user is mid-edit, so the compilation has errors of its own.
        var slices =
            $$"""
            namespace App
            {
                public sealed record Ping(int Id) : ICommand<int>;

                {{Sources.CommandHandler("PingHandler", "Ping", "int")}}
                {{Sources.CommandHandler("BrokenHandler", "Missing", "int")}}
            }
            """;

        // Act
        var output = GeneratorHarness.Run(Sources.AppSlices, slices);

        // Assert
        var text = output.Single();
        Assert.Contains("global::App.PingHandler", text);
        Assert.DoesNotContain("BrokenHandler", text);
    }

    [TestMethod]
    public void InterfaceContainer_EmitsPartialInterface()
    {
        // Arrange
        var source =
            $$"""
            public sealed record Ping(int Id) : ICommand<int>;

            {{Sources.CommandHandler("PingHandler", "Ping", "int")}}

            public partial interface ISlices
            {
                [RegisterSlices]
                public static partial IVerticallyBuilder Add(IVerticallyBuilder builder);
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        Assert.Contains("partial interface ISlices", output.Single());
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void TypeNames_KeepNullabilityArraysTuplesAndKeywords()
    {
        // Arrange
        var slices =
            $$"""
            public sealed record GlobalQuery(int Id) : IQuery<List<string?>>;

            {{Sources.QueryHandler("GlobalQueryHandler", "GlobalQuery", "List<string?>")}}

            namespace App
            {
                public sealed record ArrayQuery(int Id) : IQuery<string?[]>;
                public sealed record TupleQuery(int Id) : IQuery<(int Count, string? Name)>;
                public sealed record MapQuery(int Id) : IQuery<Dictionary<string, List<int?>>>;
                public sealed record @event(int Id) : ICommand<int>;

                {{Sources.QueryHandler("ArrayQueryHandler", "ArrayQuery", "string?[]")}}
                {{Sources.QueryHandler("TupleQueryHandler", "TupleQuery", "(int Count, string? Name)")}}
                {{Sources.QueryHandler("MapQueryHandler", "MapQuery", "Dictionary<string, List<int?>>")}}
                {{Sources.CommandHandler("@class", "@event", "int")}}
            }
            """;

        // Act
        var output = GeneratorHarness.Run(Sources.AppSlices, slices);

        // Assert
        GeneratorHarness.VerifySnapshot(output.Single(), "TypeNames");
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void NullableDisabledProject_CompilesCleanly()
    {
        // Arrange
        var compilation = GeneratorHarness.CreateCompilation(
            [Sources.AppSlices, Sources.MixedSlices],
            NullableContextOptions.Disable);

        // Act
        var output = GeneratorHarness.Run(compilation);

        // Assert
        Assert.Contains("handlers.AddFeature<global::App.Issues.CreateIssue>();", output.Single());
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void MethodContainers_GlobalNamespaceNestedTypesAndParameterNames_AreReproduced()
    {
        // Arrange
        var source =
            $$"""
            public sealed record Ping(int Id) : ICommand<int>;

            {{Sources.CommandHandler("PingHandler", "Ping", "int")}}

            public static partial class GlobalSlices
            {
                [RegisterSlices]
                internal static partial IVerticallyBuilder Add(this IVerticallyBuilder @class);
            }

            namespace App.Hosting
            {
                public partial class Outer
                {
                    internal partial record Middle
                    {
                        private partial struct Inner
                        {
                            internal partial record struct @event
                            {
                                [RegisterSlices]
                                public static partial IVerticallyBuilder @new(IVerticallyBuilder handlers);
                            }
                        }

                        internal static IVerticallyBuilder CallInner(IVerticallyBuilder builder) => Inner.@event.@new(builder);
                    }
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        CollectionAssert.AreEquivalent(
            new[] { "GlobalSlices.Add.g.cs", "App.Hosting.Outer.Middle.Inner.event.new.g.cs" },
            output.Files.Keys.ToArray());
        GeneratorHarness.VerifySnapshot(output.Files["GlobalSlices.Add.g.cs"], "GlobalNamespaceMethod");
        GeneratorHarness.VerifySnapshot(output.Files["App.Hosting.Outer.Middle.Inner.event.new.g.cs"], "NestedContainerMethod");
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void NoSlices_EmitsMethodThatReturnsBuilder()
    {
        // Arrange - Act
        var output = GeneratorHarness.Run(Sources.AppSlices);

        // Assert
        GeneratorHarness.VerifySnapshot(output.Single(), "NoSlices");
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void PartialSliceDeclaredTwice_IsRegisteredOnce()
    {
        // Arrange
        const string slices =
            """
            namespace App
            {
                public sealed record Ping(int Id) : ICommand<int>;
                public sealed record Pong(int Id) : ICommand<int>;

                public sealed partial class PingPong : ICommandHandler<Ping, int>
                {
                    public Task<Result<int>> HandleAsync(Ping command, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();
                }

                public sealed partial class PingPong : ICommandHandler<Pong, int>, IValidator<Ping>, IAsyncValidator<Pong>
                {
                    public Task<Result<int>> HandleAsync(Pong command, CancellationToken cancellationToken = default) =>
                        throw new NotSupportedException();

                    public ValidationErrors Validate(Ping input) => ValidationErrors.Create();

                    public Task<ValidationErrors> ValidateAsync(Pong input, CancellationToken cancellationToken = default) =>
                        Task.FromResult(ValidationErrors.Create());
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(Sources.AppSlices, slices);

        // Assert
        var lines = output.Single().Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.StartsWith("handlers.", StringComparison.Ordinal))
            .ToArray();
        Assert.AreSequenceEqual(
            [
                "handlers.AddCommandHandler<global::App.PingPong, global::App.Ping, int>();",
                "handlers.AddCommandHandler<global::App.PingPong, global::App.Pong, int>();",
                "handlers.AddValidator<global::App.PingPong>();",
            ],
            lines);
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void TwoHandlersForOneRequest_EmitsBoth()
    {
        // Arrange
        var slices =
            $$"""
            namespace App
            {
                public sealed record Ping(int Id) : ICommand<int>;

                {{Sources.CommandHandler("FirstHandler", "Ping", "int")}}
                {{Sources.CommandHandler("SecondHandler", "Ping", "int")}}
            }
            """;

        // Act
        var output = GeneratorHarness.Run(Sources.AppSlices, slices);

        // Assert
        var text = output.Single();
        Assert.Contains("handlers.AddCommandHandler<global::App.FirstHandler, global::App.Ping, int>();", text);
        Assert.Contains("handlers.AddCommandHandler<global::App.SecondHandler, global::App.Ping, int>();", text);
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    [DataRow("public static partial void Add(this IVerticallyBuilder builder);", DisplayName = "void return")]
    [DataRow("public static partial IServiceProviderIsService Add(this IVerticallyBuilder builder);", DisplayName = "other return type")]
    [DataRow("public static partial IVerticallyBuilder Add(this IVerticallyBuilder builder, int extra);", DisplayName = "two parameters")]
    [DataRow("public static partial IVerticallyBuilder Add(this IBehaviorRegistrationBuilder builder);", DisplayName = "wrong parameter type")]
    [DataRow("public static partial IVerticallyBuilder Add(ref IVerticallyBuilder builder);", DisplayName = "ref parameter")]
    [DataRow("public static partial IVerticallyBuilder Add<T>(this IVerticallyBuilder builder);", DisplayName = "generic method")]
    [DataRow("public static IVerticallyBuilder Add(this IVerticallyBuilder builder) => builder;", DisplayName = "not partial")]
    [DataRow(
        "public static partial IVerticallyBuilder Add(this IVerticallyBuilder builder);\n" +
        "public static partial IVerticallyBuilder Add(this IVerticallyBuilder builder) => builder;",
        DisplayName = "already implemented")]
    public void WrongMethodShape_EmitsNothing(string method)
    {
        // Arrange
        var source =
            $$"""
            using Microsoft.Extensions.DependencyInjection;

            public static partial class Slices
            {
                [RegisterSlices]
                {{method}}
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        Assert.IsEmpty(output.Files);
    }

    [TestMethod]
    [DataRow("public static class Slices", DisplayName = "container not partial")]
    [DataRow("public static partial class Slices<T>", DisplayName = "generic container")]
    public void WrongContainer_EmitsNothing(string container)
    {
        // Arrange
        var source =
            $$"""
            {{container}}
            {
                [RegisterSlices]
                public static partial IVerticallyBuilder Add(IVerticallyBuilder builder);
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        Assert.IsEmpty(output.Files);
    }

    [TestMethod]
    public void InstanceMethod_EmitsNothing()
    {
        // Arrange
        const string source =
            """
            public partial class Slices
            {
                [RegisterSlices]
                public partial IVerticallyBuilder Add(IVerticallyBuilder builder);
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        Assert.IsEmpty(output.Files);
    }

    [TestMethod]
    public void NestedContainerNotPartial_EmitsNothing()
    {
        // Arrange
        const string source =
            """
            public class Outer
            {
                public static partial class Slices
                {
                    [RegisterSlices]
                    public static partial IVerticallyBuilder Add(IVerticallyBuilder builder);
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        Assert.IsEmpty(output.Files);
    }
}
