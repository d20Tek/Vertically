namespace D20Tek.Vertically.Generators.Tests.Infrastructure;

/// <summary>Source snippets shared by the generator output tests.</summary>
internal static class Sources
{
    /// <summary>A whole-project <c>[RegisterSlices]</c> method in namespace <c>App</c>.</summary>
    public const string AppSlices =
        """
        namespace App
        {
            public static partial class AppSlices
            {
                [RegisterSlices]
                public static partial IVerticallyBuilder AddAppSlices(this IVerticallyBuilder builder);
            }
        }
        """;

    /// <summary>Features, nested features, loose handlers and validators, and a multi-contract class.</summary>
    public const string MixedSlices =
        """
        namespace App.Issues
        {
            public sealed class CreateIssue : IFeature
            {
                public void Register(IVerticallyBuilder builder) =>
                    builder.Handlers.AddCommandHandler<Handler, Command, string>().AddValidator<Validator>();

                public sealed record Command(string Title) : ICommand<string>;

                public sealed class Validator : IValidator<Command>
                {
                    public ValidationErrors Validate(Command input) => ValidationErrors.Create();
                }

                public sealed class Handler : ICommandHandler<Command, string>
                {
                    public Task<Result<string>> HandleAsync(Command command, CancellationToken cancellationToken = default) =>
                        Task.FromResult(Result<string>.Success(command.Title));
                }
            }

            public sealed class AssignIssue : IFeature
            {
                public void Register(IVerticallyBuilder builder) =>
                    builder.Handlers.AddFeature<Notify>();

                public sealed class Notify : IFeature
                {
                    public void Register(IVerticallyBuilder builder) { }
                }
            }
        }

        namespace App.Reports
        {
            public static class CountIssues
            {
                public sealed record Query(int Status) : IQuery<int>;

                internal sealed class Handler : IQueryHandler<Query, int>
                {
                    public Task<Result<int>> HandleAsync(Query query, CancellationToken cancellationToken = default) =>
                        Task.FromResult(Result<int>.Success(query.Status));
                }

                public sealed class Validator : IAsyncValidator<Query>
                {
                    public Task<ValidationErrors> ValidateAsync(Query input, CancellationToken cancellationToken = default) =>
                        Task.FromResult(ValidationErrors.Create());
                }
            }

            public sealed record AuditCommand(string Note) : ICommand<string>;

            public sealed record AuditQuery(int Id) : IQuery<int>;

            public sealed class Audit : IQueryHandler<AuditQuery, int>, IValidator<AuditCommand>, ICommandHandler<AuditCommand, string>
            {
                public Task<Result<string>> HandleAsync(AuditCommand command, CancellationToken cancellationToken = default) =>
                    Task.FromResult(Result<string>.Success(command.Note));

                public Task<Result<int>> HandleAsync(AuditQuery query, CancellationToken cancellationToken = default) =>
                    Task.FromResult(Result<int>.Success(query.Id));

                public ValidationErrors Validate(AuditCommand input) => ValidationErrors.Create();
            }

            public sealed record RecordQuery(int Id) : IQuery<string>;

            public sealed record RecordQueryHandler : IQueryHandler<RecordQuery, string>
            {
                public Task<Result<string>> HandleAsync(RecordQuery query, CancellationToken cancellationToken = default) =>
                    Task.FromResult(Result<string>.Success(query.Id.ToString()));
            }
        }
        """;

    /// <summary>A partial feature with private nested types, so the generator writes its <c>Register</c>.</summary>
    public const string PartialFeature =
        """
        namespace App.Archive
        {
            public sealed partial class ArchiveIssue : IFeature
            {
                public sealed record Command(int Id) : ICommand<bool>;

                private sealed class Validator : IValidator<Command>
                {
                    public ValidationErrors Validate(Command input) => ValidationErrors.Create();
                }

                private sealed class Handler : ICommandHandler<Command, bool>
                {
                    public Task<Result<bool>> HandleAsync(Command command, CancellationToken cancellationToken = default) =>
                        Task.FromResult(Result<bool>.Success(command.Id > 0));
                }
            }
        }
        """;

    /// <summary>
    /// A partial feature without <c>Register</c>, in a namespace of its own, which opts a project in to
    /// generated registration without causing a diagnostic or touching the types under test.
    /// </summary>
    public const string OptInSignal =
        """
        namespace OptIn
        {
            public sealed partial class Signal : IFeature
            {
                public sealed record Command : ICommand<int>;

                public sealed class Handler : ICommandHandler<Command, int>
                {
                    public Task<Result<int>> HandleAsync(Command command, CancellationToken cancellationToken = default) =>
                        Task.FromResult(Result<int>.Success(1));
                }
            }
        }
        """;

    /// <summary>A command handler body that does nothing useful, for brevity in snippets.</summary>
    public static string CommandHandler(string name, string command, string result, string modifiers = "public sealed") =>
        $$"""
        {{modifiers}} class {{name}} : ICommandHandler<{{command}}, {{result}}>
        {
            public Task<Result<{{result}}>> HandleAsync({{command}} command, CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();
        }
        """;

    /// <summary>A query handler body that does nothing useful, for brevity in snippets.</summary>
    public static string QueryHandler(string name, string query, string result, string modifiers = "public sealed") =>
        $$"""
        {{modifiers}} class {{name}} : IQueryHandler<{{query}}, {{result}}>
        {
            public Task<Result<{{result}}>> HandleAsync({{query}} query, CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();
        }
        """;

    /// <summary>An open generic behavior that only calls the next step, with the given constraints.</summary>
    public static string Behavior(string name, string constraints = "where TRequest : notnull where TResult : notnull") =>
        $$"""
        public sealed class {{name}}<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
            {{constraints}}
        {
            public Task<Result<TResult>> HandleAsync(
                TRequest request, RequestHandlerDelegate<TResult> next, CancellationToken cancellationToken = default) => next();
        }
        """;

    /// <summary>
    /// <c>[RegisterBehavior]</c> methods in namespace <c>App</c> for a behavior with no constraints
    /// and one constrained to commands.
    /// </summary>
    public static readonly string AppBehaviors =
        $$"""
        namespace App
        {
            {{Behavior("Retry")}}

            {{Behavior("CommandsOnly", "where TRequest : ICommand<TResult> where TResult : notnull")}}

            public static partial class AppBehaviors
            {
                [RegisterBehavior(typeof(Retry<,>))]
                public static partial IBehaviorRegistrationBuilder AddRetry(this IBehaviorRegistrationBuilder behaviors);

                [RegisterBehavior(typeof(CommandsOnly<,>))]
                public static partial IBehaviorRegistrationBuilder AddCommandsOnly(this IBehaviorRegistrationBuilder behaviors);
            }
        }
        """;
}
