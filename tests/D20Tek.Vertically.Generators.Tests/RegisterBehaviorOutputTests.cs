namespace D20Tek.Vertically.Generators.Tests;

[TestClass]
public sealed class RegisterBehaviorOutputTests
{
    [TestMethod]
    public void EveryHandlerContract_GetsAClosedForm_SortedByRequest()
    {
        // Arrange - Act
        var output = GeneratorHarness.Run(Sources.AppBehaviors, Sources.MixedSlices, Sources.PartialFeature);

        // Assert
        GeneratorHarness.VerifySnapshot(output.Files["App.AppBehaviors.AddRetry.g.cs"], "BehaviorMethod");
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void ConstraintsExcludeQueries_QueriesAreSkipped_AfterClosedForms()
    {
        // Arrange - Act
        var output = GeneratorHarness.Run(Sources.AppBehaviors, Sources.MixedSlices, Sources.PartialFeature);

        // Assert
        GeneratorHarness.VerifySnapshot(output.Files["App.AppBehaviors.AddCommandsOnly.g.cs"], "BehaviorMethodConstraints");
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void NoHandlers_StillAddsTheBehavior()
    {
        // Arrange - Act
        var output = GeneratorHarness.Run(Sources.AppBehaviors);

        // Assert
        GeneratorHarness.VerifySnapshot(output.Files["App.AppBehaviors.AddRetry.g.cs"], "BehaviorMethodNoHandlers");
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void GlobalNamespace_NestedContainer_ParameterNamedMap()
    {
        // Arrange
        var source =
            $$"""
            {{Sources.Behavior("Retry")}}

            public sealed record Ping : ICommand<int>;

            {{Sources.CommandHandler("PingHandler", "Ping", "int")}}

            public static partial class Outer
            {
                internal static partial class Behaviors
                {
                    [RegisterBehavior(typeof(Retry<,>))]
                    internal static partial IBehaviorRegistrationBuilder AddRetry(IBehaviorRegistrationBuilder map);
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        GeneratorHarness.VerifySnapshot(output.Files["Outer.Behaviors.AddRetry.g.cs"], "BehaviorMethodGlobalNamespace");
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void TypesGeneratedCodeCantName_AreLeftOut_AndDuplicatesMerge()
    {
        // Arrange
        var source =
            $$"""
            namespace App
            {
                public sealed record Ping : ICommand<int>;

                [Obsolete("Old")]
                public sealed record OldPing : ICommand<int>;

                public static class Hidden
                {
                    private sealed record Secret : ICommand<int>;

                    {{Sources.CommandHandler("SecretHandler", "Secret", "int", "private sealed")}}
                }

                {{Sources.CommandHandler("PingHandler", "Ping", "int")}}

                [ExcludeFromRegistration]
                {{Sources.CommandHandler("AlternativePingHandler", "Ping", "int")}}

                {{Sources.CommandHandler("SecondPingHandler", "Ping", "int")}}

            #pragma warning disable CS0618
                {{Sources.CommandHandler("OldPingHandler", "OldPing", "int")}}
            #pragma warning restore CS0618
            }
            """;

        // Act
        var output = GeneratorHarness.Run(Sources.AppBehaviors, source);

        // Assert
        var retry = output.Files["App.AppBehaviors.AddRetry.g.cs"];
        Assert.Contains(".Add<global::App.Retry<global::App.Ping, int>, global::App.Ping, int>());", retry);
        Assert.DoesNotContain("OldPing", retry);
        Assert.DoesNotContain("Secret", retry);
        GeneratorHarness.AssertGeneratedCodeCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    [DataRow("where TRequest : class", "public sealed record Ping : ICommand<int>;", true, DisplayName = "class: record class")]
    [DataRow("where TRequest : class", "public record struct Ping : ICommand<int>;", false, DisplayName = "class: record struct")]
    [DataRow("where TRequest : struct", "public record struct Ping : ICommand<int>;", true, DisplayName = "struct: record struct")]
    [DataRow("where TRequest : struct", "public sealed record Ping : ICommand<int>;", false, DisplayName = "struct: record class")]
    [DataRow("where TRequest : unmanaged", "public record struct Ping(int Id) : ICommand<int>;", true, DisplayName = "unmanaged: unmanaged struct")]
    [DataRow("where TRequest : unmanaged", "public record struct Ping(string Id) : ICommand<int>;", false, DisplayName = "unmanaged: struct with a reference")]
    [DataRow("where TRequest : notnull, new()", "public sealed record Ping : ICommand<int>;", true, DisplayName = "new(): parameterless")]
    [DataRow("where TRequest : notnull, new()", "public sealed record Ping(int Id) : ICommand<int>;", false, DisplayName = "new(): positional record")]
    [DataRow("where TRequest : notnull, new()", "public record struct Ping(int Id) : ICommand<int>;", true, DisplayName = "new(): struct")]
    [DataRow("where TRequest : notnull, new()", "public abstract record Ping : ICommand<int>;", false, DisplayName = "new(): abstract")]
    [DataRow("where TRequest : notnull, new()", "public interface Ping : ICommand<int>;", false, DisplayName = "new(): interface")]
    [DataRow("where TRequest : ICommand<TResult>", "public record struct Ping : ICommand<int>;", true, DisplayName = "type: boxing")]
    [DataRow("where TRequest : ICommand<TResult>", "public sealed record Ping : IQuery<int>;", false, DisplayName = "type: not implemented")]
    [DataRow("where TRequest : Ping", "public record Ping : ICommand<int>;", true, DisplayName = "type: identity")]
    [DataRow(
        "where TRequest : IEnumerable<TResult[]>",
        "public sealed class Ping : List<int[]>, ICommand<int>;",
        true,
        DisplayName = "type: array of a type parameter")]
    [DataRow(
        "where TRequest : Outer<TResult>.IMarker",
        "public sealed record Ping : ICommand<int>, Outer<int>.IMarker; public static class Outer<T> { public interface IMarker; }",
        true,
        DisplayName = "type: nested in a generic type")]
    [DataRow(
        "where TRequest : Outer<TResult>.IMarker",
        "public sealed record Ping : ICommand<int>, Outer<long>.IMarker; public static class Outer<T> { public interface IMarker; }",
        false,
        DisplayName = "type: nested in a generic type, other argument")]
    public void Constraints_DecideAddOrSkip_LikeTheCompiler(string constraints, string request, bool expectAdd)
    {
        // Arrange - Add for an unsatisfied constraint wouldn't compile, so a clean build checks every Add.
        var handler = request.Contains("IQuery", StringComparison.Ordinal)
            ? Sources.QueryHandler("PingHandler", "Ping", "int")
            : Sources.CommandHandler("PingHandler", "Ping", "int");
        var source =
            $$"""
            namespace App
            {
                {{request}}

                {{handler}}

                {{Sources.Behavior("Checked", constraints + " where TResult : notnull")}}

                public static partial class Behaviors
                {
                    [RegisterBehavior(typeof(Checked<,>))]
                    public static partial IBehaviorRegistrationBuilder AddChecked(this IBehaviorRegistrationBuilder behaviors);
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        var expected = expectAdd
            ? ".Add<global::App.Checked<global::App.Ping, int>, global::App.Ping, int>());"
            : ".Skip<global::App.Ping, int>());";
        Assert.Contains(expected, output.Single());
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void UserDefinedConversion_DoesNotSatisfyConstraint()
    {
        // Arrange
        var source =
            $$"""
            namespace App
            {
                public sealed class Answer;

                public record struct Ping : ICommand<Answer>
                {
                    public static implicit operator Answer(Ping ping) => new();
                }

                {{Sources.CommandHandler("PingHandler", "Ping", "Answer")}}

                {{Sources.Behavior("Checked", "where TRequest : notnull, TResult where TResult : notnull")}}

                public static partial class Behaviors
                {
                    [RegisterBehavior(typeof(Checked<,>))]
                    public static partial IBehaviorRegistrationBuilder AddChecked(this IBehaviorRegistrationBuilder behaviors);
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        Assert.Contains(".Skip<global::App.Ping, global::App.Answer>());", output.Single());
        GeneratorHarness.AssertCompilesCleanly(output.Compilation);
    }

    [TestMethod]
    public void NullableValueTypeResult_DoesNotSatisfyStructConstraint()
    {
        // Arrange - an int? result already warns against the notnull constraint in the user's own code.
        var source =
            $$"""
            namespace App
            {
                public sealed record Ping : IQuery<int?>;

                {{Sources.QueryHandler("PingHandler", "Ping", "int?")}}

                {{Sources.Behavior("Checked", "where TRequest : notnull where TResult : struct")}}

                public static partial class Behaviors
                {
                    [RegisterBehavior(typeof(Checked<,>))]
                    public static partial IBehaviorRegistrationBuilder AddChecked(this IBehaviorRegistrationBuilder behaviors);
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        Assert.Contains(".Skip<global::App.Ping, int?>());", output.Single());
        Assert.IsEmpty(output.Compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    [TestMethod]
    public void ConstraintThatDoesntCompile_DoesNotStopTheGenerator()
    {
        // Arrange - CS0306: a pointer can't be a type argument. The generator must still finish.
        var source =
            $$"""
            namespace App
            {
                public sealed record Ping : ICommand<int>;

                {{Sources.CommandHandler("PingHandler", "Ping", "int")}}

                {{Sources.Behavior("Checked", "where TRequest : IEnumerable<int*> where TResult : notnull")}}

                public static partial class Behaviors
                {
                    [RegisterBehavior(typeof(Checked<,>))]
                    public static partial IBehaviorRegistrationBuilder AddChecked(this IBehaviorRegistrationBuilder behaviors);
                }
            }
            """;

        // Act
        var output = GeneratorHarness.Run(source);

        // Assert
        Assert.Contains(".Skip<global::App.Ping, int>());", output.Single());
    }

    [TestMethod]
    [DataRow("[RegisterBehavior(typeof(Retry<,>))] public partial IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b);", DisplayName = "not static")]
    [DataRow("[RegisterBehavior(typeof(Retry<,>))] public static partial IVerticallyBuilder Add(IVerticallyBuilder b);", DisplayName = "wrong builder")]
    [DataRow("[RegisterBehavior(typeof(Retry<int, int>))] public static partial IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b);", DisplayName = "closed behavior")]
    [DataRow("[RegisterBehavior(typeof(Base<,>))] public static partial IBehaviorRegistrationBuilder Add(IBehaviorRegistrationBuilder b);", DisplayName = "abstract behavior")]
    public void WrongShape_GeneratesNothing(string method)
    {
        // Arrange
        var source =
            $$"""
            {{Sources.Behavior("Retry")}}

            public abstract class Base<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
                where TRequest : notnull
                where TResult : notnull
            {
                public abstract Task<Result<TResult>> HandleAsync(
                    TRequest request, RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken = default);
            }

            public partial class Behaviors { {{method}} }
            """;

        // Act
        var output = GeneratorHarness.Run(GeneratorHarness.CreateCompilation([source]));

        // Assert
        Assert.IsEmpty(output.Files);
    }
}
